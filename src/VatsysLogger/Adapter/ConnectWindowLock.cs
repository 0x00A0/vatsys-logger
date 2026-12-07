// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Threading;
using vatsys;
using VatsysLogger.Core;
using VatsysLogger.Internals;

namespace VatsysLogger
{
    /// <summary>
    /// While a recording is selected: whenever Playback is chosen in the vatSys connect window,
    /// its callsign field holds the recorded controller's callsign, its password field holds
    /// <see cref="PlaybackServerEndpoint.Password"/>, and both are locked. The login vatSys keeps
    /// and saves is copied before a playback login and written back when a playback connection
    /// ends and when this lock is disposed.
    /// </summary>
    /// <remarks>
    /// Created, refreshed and disposed on the GUI thread. The lock follows the window through its
    /// own events; <see cref="Refresh"/> is also called from a timer to find a connect window
    /// that vatSys creates later.
    /// </remarks>
    internal sealed class ConnectWindowLock : IDisposable
    {
        private readonly PlaybackAccess _access;
        private readonly LoginFieldLock _fieldLock;
        private readonly SavedLoginCopy _savedLogin = new SavedLoginCopy();
        private readonly Action<Exception> _failed;
        private ConnectWindowFields _window;
        private bool _refreshing;
        private volatile bool _disposed;
        private int _failedOnce;

        /// <param name="failed">
        /// Called once, on the GUI thread, when the connect window could not be locked. The
        /// caller then stops playback and disposes this lock, which puts back what it changed.
        /// </param>
        public ConnectWindowLock(
            PlaybackAccess access, string recordedCallsign, Action<Exception> failed)
        {
            _access = access;
            _fieldLock = new LoginFieldLock(recordedCallsign);
            _failed = failed;
            Network.Disconnected += OnDisconnected;
            Refresh();
        }

        /// <summary>Follows a connect window vatSys made since the last call, then locks or unlocks its fields.</summary>
        public void Refresh()
        {
            if (_disposed || _refreshing)
            {
                return;
            }

            _refreshing = true;
            try
            {
                FollowWindow();
                if (_window == null)
                {
                    return;
                }

                var onPlayback = OnPlayback();
                if (_window.LocalEntryChosen)
                {
                    // Copied before the callsign changes: vatSys then works out range and controller info anew.
                    _savedLogin.PlaybackChosen(onPlayback, _access.CopySavedLogin);
                    _window.Show(_fieldLock.Lock(_window.Read));
                    _window.Lock();
                }
                else
                {
                    _fieldLock.ServerSeen(_window.ChosenServer);
                    _savedLogin.OtherServerChosen(onPlayback);
                    ShowBack(_window);
                }
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
            finally
            {
                _refreshing = false;
            }
        }

        /// <summary>
        /// Connects vatSys to Playback the way the controller would: chooses Playback in the
        /// connect window, which locks the fields, and presses its connect button. Returns null
        /// when vatSys is connecting or already connected to Playback, otherwise why it cannot.
        /// Never presses the button while vatSys is connected: that would disconnect it.
        /// </summary>
        public string Connect()
        {
            if (Network.IsConnected)
            {
                return OnPlayback() ? null : "Disconnect vatSys first, then press play.";
            }

            try
            {
                _access.ConnectWindow.Ensure();
                Refresh();
                if (_window == null || !_window.ChooseLocalEntry())
                {
                    return "Playback is not in the connect window.";
                }

                Refresh();
                if (!_fieldLock.IsLocked)
                {
                    return "The connect window could not be locked.";
                }

                return _window.PressConnect() ? null : "vatSys is not ready to connect. Check name, CID and rating in the connect window.";
            }
            catch (Exception ex)
            {
                return "vatSys could not connect: " + (ex.InnerException ?? ex).Message;
            }
        }

        /// <summary>
        /// Unlocks the fields, puts back what the controller had, chooses the server the controller
        /// had before Playback, then writes the saved login back if it is still held.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Network.Disconnected -= OnDisconnected;

            // The window first: showing the controller's callsign back makes vatSys work out range
            // and controller info anew, and the write-back after it puts the copied ones back.
            var window = _window;
            _window = null;
            try
            {
                if (window != null && !window.Window.IsDisposed)
                {
                    PutBack(window);
                }
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("The connect window could not be put back after playback: " + ex.Message);
            }
            finally
            {
                _fieldLock.Unlocked();
            }

            try
            {
                _savedLogin.PlaybackStopped();
            }
            catch (Exception ex)
            {
                ReportWriteBackFailure(ex);
            }
        }

        private void PutBack(ConnectWindowFields window)
        {
            try
            {
                window.Unwatch(OnWindowChanged);
            }
            catch (Exception)
            {
                // The fields are still put back below.
            }

            var server = _fieldLock.ControllersServer;
            var playbackChosen = window.LocalEntryChosen;
            ShowBack(window);

            // Chosen before the Playback entry is removed, so the list keeps a server chosen.
            if (playbackChosen && server != null)
            {
                window.ChooseServer(server);
            }
        }

        /// <summary>
        /// Shows the controller's values back and unlocks the fields, even when showing fails. The
        /// values are only dropped once they are shown, so a failed attempt can be repeated.
        /// </summary>
        private void ShowBack(ConnectWindowFields window)
        {
            var controllers = _fieldLock.ControllersFields;
            if (controllers == null)
            {
                return;
            }

            try
            {
                window.Show(controllers);
            }
            finally
            {
                window.Unlock();
            }

            _fieldLock.Unlocked();
        }

        /// <summary>Starts watching the window vatSys has now, if it is not the one already watched.</summary>
        private void FollowWindow()
        {
            var current = _access.ConnectWindow.Current();
            if (ReferenceEquals(current?.Window, _window?.Window))
            {
                return;
            }

            // vatSys only makes a new window when the old one is disposed; nothing can be put back there.
            var previous = _window;
            _window = null;
            _fieldLock.Unlocked();
            if (previous != null && !previous.Window.IsDisposed)
            {
                previous.Unwatch(OnWindowChanged);
            }

            current?.Watch(OnWindowChanged);
            _window = current;
        }

        /// <summary>Playback is offered for as long as this lock lives.</summary>
        private static bool OnPlayback()
        {
            return PlaybackServerEndpoint.IsPlaybackConnection(Network.ServerIP, playbackOffered: true);
        }

        private void OnWindowChanged(object sender, EventArgs e)
        {
            Refresh();
        }

        /// <summary>
        /// Runs on whichever thread vatSys disconnects on, right after vatSys has saved the login
        /// of the connection that ended. When that was a playback, the copy is written back now,
        /// before anything else can save it.
        /// </summary>
        private void OnDisconnected(object sender, EventArgs e)
        {
            try
            {
                _savedLogin.ConnectionEnded(OnPlayback());
            }
            catch (Exception ex)
            {
                ReportWriteBackFailure(ex);
            }
        }

        private void Fail(Exception ex)
        {
            if (Interlocked.Exchange(ref _failedOnce, 1) != 0)
            {
                return;
            }

            try
            {
                _failed(ex);
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        private static void ReportWriteBackFailure(Exception ex)
        {
            VatsysInternals.Report("Your saved login could not all be put back after playback: " + ex.Message);
        }
    }
}
