// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;
using vatsys;
using VatsysLogger.Core;
using VatsysLogger.Internals;
using VatsysLogger.Transport;

namespace VatsysLogger
{
    /// <summary>
    /// Picks a recording and plays it through the playback server. Selecting a recording starts
    /// the server and offers it in the vatSys connect window as "Playback"; closing the window
    /// disconnects vatSys from it, stops it and puts the connect window's local entry back.
    /// </summary>
    internal sealed class PlaybackWindow : BaseForm
    {
        private const string TimeOfDay = "HH:mm:ss";

        private const int ClientWidth = 440;
        private const int LabelWidth = 96;
        private const int TimeWidth = 80;
        private const int Gap = 8;
        private const int SpeedWidth = 40;
        private const int CaptionWidth = 56;
        private const int IconWidth = 40;
        private const int OptionWidth = 170;
        private static readonly int[] Speeds = { 1, 2, 4, 8, 16 };

        /// <summary>How far the forward button moves playback.</summary>
        private static readonly TimeSpan ForwardStep = TimeSpan.FromMinutes(1);

        private readonly IconButton _play;
        private readonly IconButton _forward;
        private readonly ChoiceButton[] _speeds;
        private readonly ChoiceButton _suppressAlerts;
        private readonly TextLabel _file;
        private readonly TextLabel _controller;
        private readonly TextLabel _first;
        private readonly TextLabel _last;
        private readonly TextLabel _now;
        private readonly PositionBar _bar;
        private readonly TextLabel _status;
        private readonly Timer _positionTimer;

        /// <summary>Wall time for the repeated-operation driver.</summary>
        private readonly Stopwatch _driverWall = Stopwatch.StartNew();
        private readonly RepeatedOperationDriver _driver;

        /// <summary>Null when this vatSys cannot be patched; playback then runs at 1x only.</summary>
        private readonly PlaybackSpeedPatch _speedPatch;
        private readonly Action<PlaybackMessage> _sendMessage;
        private readonly AlertSuppressionPatch _alertPatch;

        private PlaybackServer _server;
        private Action _restoreEntry;
        private ConnectWindowLock _connectWindowLock;
        private volatile bool _offering;
        private string _recordedController;
        private DateTime _recordingStart;

        public PlaybackWindow()
        {
            const int m = WindowLayout.Margin;
            const int row = WindowLayout.RowHeight;
            const int valueX = m + LabelWidth;
            const int valueWidth = ClientWidth - valueX - m;
            const int detailsY = m + WindowLayout.ButtonHeight + m;
            const int barY = detailsY + (2 * row) + m;
            const int barX = m + TimeWidth + Gap;
            const int lastX = ClientWidth - m - TimeWidth;
            const int barWidth = lastX - Gap - barX;
            const int buttonsY = barY + (2 * row) + m;
            const int speedX = m + (2 * (IconWidth + Gap)) + Gap;
            const int optionsY = buttonsY + WindowLayout.ButtonHeight + m;
            const int statusY = optionsY + WindowLayout.ButtonHeight + m;
            const int statusHeight = 2 * row;

            WindowLayout.FixedDialog(this, "Playback", "VatsysLoggerPlayback", ClientWidth, statusY + statusHeight + m);

            var browse = WindowLayout.Button(this, m, m, 110, "Browse...");

            WindowLayout.Line(this, m, detailsY, LabelWidth, "File");
            WindowLayout.Line(this, m, detailsY + row, LabelWidth, "Controller");
            _file = WindowLayout.Line(this, valueX, detailsY, valueWidth);
            _controller = WindowLayout.Line(this, valueX, detailsY + row, valueWidth);

            _first = WindowLayout.Line(this, m, barY, TimeWidth);
            _bar = WindowLayout.PositionBar(this, barX, barY, barWidth);
            _last = WindowLayout.Line(this, lastX, barY, TimeWidth);
            _now = WindowLayout.Line(this, barX, barY + row, barWidth);

            _play = WindowLayout.Icon(this, m, buttonsY, IconWidth, PlayerIcon.Play);
            _forward = WindowLayout.Icon(this, m + IconWidth + Gap, buttonsY, IconWidth, PlayerIcon.Forward);
            WindowLayout.ButtonCaption(this, speedX, buttonsY, CaptionWidth, "Speed");
            _speeds = new ChoiceButton[Speeds.Length];
            for (var i = 0; i < Speeds.Length; i++)
            {
                var speed = Speeds[i];
                _speeds[i] = WindowLayout.Choice(this, speedX + CaptionWidth + (i * (SpeedWidth + Gap)), buttonsY, SpeedWidth, speed.ToString(CultureInfo.InvariantCulture) + "x");
                _speeds[i].Click += (s, e) => Guard(() => ChangeSpeed(speed));
            }

            VatsysInternals.AlertSuppression.TryGet(out _alertPatch);
            _suppressAlerts = WindowLayout.Choice(this, m, optionsY, OptionWidth, "Suppress alerts");
            _suppressAlerts.Enabled = _alertPatch != null;
            _suppressAlerts.Click += (s, e) => _suppressAlerts.Selected = !_suppressAlerts.Selected;

            // Playing the audio of the frequencies is not built yet; the option is shown, never selectable.
            WindowLayout.Choice(this, m + OptionWidth + Gap, optionsY, OptionWidth, "Play audio").Enabled = false;

            _status = WindowLayout.Text(this, m, statusY, ClientWidth - (2 * m), statusHeight);

            browse.Click += (s, e) => Guard(Browse);
            _play.Click += (s, e) => Guard(PlayOrPause);
            _forward.Click += (s, e) => Guard(Forward);
            _bar.PositionClicked += position => Guard(() => JumpTo(position));

            _driver = new RepeatedOperationDriver(new VatsysFdrControl(IsOnPlayback));
            VatsysInternals.PlaybackSpeed.TryGet(out _speedPatch);
            VatsysInternals.SendMessage.TryGet(out _sendMessage);

            // The clock runs on the server thread; the window reads its position a few times a second.
            // The same tick finds a connect window that vatSys creates after a recording was selected,
            // and performs the repeated operations on the GUI thread.
            _positionTimer = new Timer { Interval = 250 };
            _positionTimer.Tick += (s, e) => Guard(() =>
            {
                ShowPosition();
                _connectWindowLock?.Refresh();
                DriveOperations();
            });
            _positionTimer.Start();

            ShowDetails(null, null);
            ShowControls();
            _status.Text = "Browse for a recording.";
        }

        /// <summary>
        /// Whether Playback is offered: a recording is selected and its server runs. Read on any thread.
        /// </summary>
        public bool IsOffering => _offering;

        /// <summary>Shows the file and recorded controller, and the recording's first and last time at the bar's ends.</summary>
        private void ShowDetails(string file, IReadOnlyList<RecordedPacket> recording)
        {
            _file.Text = file ?? "-";
            _controller.Text = _recordedController ?? "-";
            _recordingStart = recording == null ? default : recording[0].Time;
            _bar.Length = recording == null ? TimeSpan.Zero : RecordingFormat.Length(recording);
            _first.Text = recording == null ? string.Empty : _recordingStart.ToString(TimeOfDay, CultureInfo.InvariantCulture);
            _last.Text = recording == null ? string.Empty : (_recordingStart + _bar.Length).ToString(TimeOfDay, CultureInfo.InvariantCulture);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Guard(_positionTimer.Dispose);
            Guard(StopServer);
            base.OnFormClosed(e);
        }

        private void Browse()
        {
            using (var dialog = new OpenFileDialog
            {
                Title = "Open a recording",
                Filter = "Recordings (*.txt)|*.txt|All files (*.*)|*.*",
                InitialDirectory = Directory.Exists(RecordingFileWriter.RecordingsFolder) ? RecordingFileWriter.RecordingsFolder : string.Empty,
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    SelectRecording(dialog.FileName);
                }
            }
        }

        private void SelectRecording(string path)
        {
            StopServer();
            _recordedController = null;
            ShowDetails(Path.GetFileName(path), null);

            if (!TryLoad(path, out var recording))
            {
                return;
            }

            _recordedController = RecordingFormat.RecordedControllerCallsign(recording);
            ShowDetails(Path.GetFileName(path), recording);

            if (!VatsysInternals.Playback.TryGet(out var playback))
            {
                _status.Text = "Playback is off: this vatSys version is not supported.";
                return;
            }

            var server = new PlaybackServer(recording, IPAddress.Parse(PlaybackServerEndpoint.Address), PlaybackServerEndpoint.Port);
            try
            {
                server.Start();
            }
            catch (SocketException ex)
            {
                server.Dispose();
                _status.Text = "The " + PlaybackServerEndpoint.Name + " server could not start on " + PlaybackServerEndpoint.Address + ":"
                    + PlaybackServerEndpoint.Port.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message;
                return;
            }

            _server = server;
            server.StateChanged += _ => MMI.InvokeOnGUI(() => Guard(ShowState));
            _restoreEntry = playback.OfferServer(PlaybackServerEndpoint.Name, PlaybackServerEndpoint.Address);
            _offering = true;
            _connectWindowLock = new ConnectWindowLock(playback, _recordedController, OnConnectWindowLockFailed);
            ShowState();
        }

        /// <summary>The connect window could not be locked, so playback stops; stopping puts back what the lock changed.</summary>
        private void OnConnectWindowLockFailed(Exception ex)
        {
            MMI.InvokeOnGUI(() => Guard(() =>
            {
                StopServer();
                _status.Text = "Playback stopped: the connect window could not be locked. " + ex.Message;
            }));
        }

        /// <summary>Reads a recording, or says why the file cannot be played.</summary>
        private bool TryLoad(string path, out IReadOnlyList<RecordedPacket> recording)
        {
            recording = null;
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _status.Text = "The file could not be read: " + ex.Message;
                return false;
            }

            if (!RecordingFormat.TryRead(text, out var packets) || RecordingFormat.RecordedControllerCallsign(packets) == null)
            {
                _status.Text = "This file is not a " + PluginInfo.DisplayName + " recording.";
                return false;
            }

            recording = packets;
            return true;
        }

        /// <summary>
        /// The play button: connects vatSys to Playback and starts playback, then pauses and
        /// resumes it. When vatSys cannot be connected the status line says why and nothing starts.
        /// </summary>
        private void PlayOrPause()
        {
            // Also while still waiting for vatSys: a connection that failed can be tried again.
            if (!_server.IsPlaybackBegun || _server.State == PlaybackServerState.WaitingForClient)
            {
                var why = _connectWindowLock?.Connect();
                if (why != null)
                {
                    _status.Text = why;
                    return;
                }

                _server.BeginPlayback();
            }
            else if (_server.IsPaused)
            {
                _server.Resume();
            }
            else
            {
                _server.Pause();
            }

            ShowState();
        }

        /// <summary>Moves playback one step forward, or to the end when less than a step is left.</summary>
        private void Forward()
        {
            var target = _server.Position + ForwardStep;
            JumpTo(target < _bar.Length ? target : _bar.Length);
        }

        private void ChangeSpeed(int speed)
        {
            _server.SetSpeed(speed);
            ShowControls();
        }

        /// <summary>
        /// A click on the bar: later than the position jumps forward, earlier does nothing.
        /// Before playback begins it sets where playback begins.
        /// </summary>
        private void JumpTo(TimeSpan position)
        {
            _server.JumpTo(position);
        }

        /// <summary>
        /// Performs the recorded controller's operations that became due. They are driven only
        /// while vatSys is connected to this playback server and its client plays; at any other
        /// time they are dropped, so nothing is ever done on another connection. Every operation
        /// taken is reported back to the server once it is finished, dropped ones included, so
        /// the server holds nothing back for it any longer.
        /// </summary>
        private void DriveOperations()
        {
            if (_server == null)
            {
                return;
            }

            // One take is one batch: what became due together since the last tick.
            _driver.Add(_server.TakeOperations());
            var onPlayback = IsOnPlayback();
            _speedPatch?.SetSpeed(onPlayback ? _server.Speed : 1);
            _alertPatch?.SetSuppressed(onPlayback && _suppressAlerts.Selected);
            if (onPlayback)
            {
                _driver.Tick(_driverWall.Elapsed);
            }
            else
            {
                _driver.Clear();
            }

            _server.Finished(_driver.TakeFinished());
            SendMessages(_server.TakeMessages(), onPlayback);
        }

        /// <summary>
        /// Has vatSys show the text messages it would not show from a packet. Like the
        /// operations they are dropped when vatSys is not on a playback connection.
        /// </summary>
        private void SendMessages(IReadOnlyList<PlaybackMessage> messages, bool onPlayback)
        {
            if (!onPlayback || _sendMessage == null)
            {
                return;
            }

            foreach (var message in messages)
            {
                try
                {
                    _sendMessage(message);
                }
                catch (Exception)
                {
                    // One message vatSys refuses must not stop playback.
                }
            }
        }

        /// <summary>
        /// Whether vatSys is on a playback connection: the playback server has a logged-in client
        /// that plays, and vatSys is connected to the playback address while Playback is offered.
        /// </summary>
        private bool IsOnPlayback()
        {
            var state = _server?.State;
            if (state != PlaybackServerState.Playing && state != PlaybackServerState.Finished)
            {
                return false;
            }

            try
            {
                return Network.IsConnected && PlaybackServerEndpoint.IsPlaybackConnection(Network.ServerIP, _offering);
            }
            catch (Exception)
            {
                // vatSys has no network yet.
                return false;
            }
        }

        /// <summary>Moves the bar and the current recorded time to the playback position.</summary>
        private void ShowPosition()
        {
            if (IsDisposed)
            {
                return;
            }

            if (_server == null)
            {
                _bar.Position = TimeSpan.Zero;
                _now.Text = string.Empty;
                return;
            }

            var position = _server.Position;
            _bar.Position = position;
            _now.Text = (_recordingStart + position).ToString(TimeOfDay, CultureInfo.InvariantCulture) + " UTC";
        }

        /// <summary>Enables the controls that can act now and shows play or pause and the selected speed.</summary>
        private void ShowControls()
        {
            var state = _server?.State ?? PlaybackServerState.Failed;
            var usable = _server != null && state != PlaybackServerState.Failed;

            // Play starts playback once per connection, then pauses and resumes it; a new
            // connection waits for play again. The icon is what a press will do.
            var begun = usable && _server.IsPlaybackBegun;
            _play.Enabled = usable && (!begun || state == PlaybackServerState.Playing || state == PlaybackServerState.WaitingForClient);
            _play.Icon = begun && state == PlaybackServerState.Playing && !_server.IsPaused ? PlayerIcon.Pause : PlayerIcon.Play;
            _bar.Enabled = usable && state != PlaybackServerState.Finished;
            _forward.Enabled = _bar.Enabled;

            var speed = usable ? _server.Speed : 1;
            for (var i = 0; i < Speeds.Length; i++)
            {
                _speeds[i].Enabled = usable && state != PlaybackServerState.Finished && (Speeds[i] == 1 || _speedPatch != null);
                _speeds[i].Selected = Speeds[i] == speed;
            }
        }

        private void ShowState()
        {
            if (_server == null || IsDisposed)
            {
                return;
            }

            ShowControls();
            var state = _server.State;
            switch (state)
            {
                case PlaybackServerState.WaitingForClient:
                    _status.Text = _server.IsPlaybackBegun
                        ? "Connecting vatSys to " + PlaybackServerEndpoint.Name + " as " + _recordedController + "."
                        : "Press play to connect vatSys as " + _recordedController + " and start.";
                    break;
                case PlaybackServerState.WaitingForStart:
                    _status.Text = "Connected. Press play.";
                    break;
                case PlaybackServerState.Playing:
                    _status.Text = _server.IsPaused ? "Paused." : "Playing.";
                    break;
                case PlaybackServerState.Finished:
                    _status.Text = "Finished.";
                    break;
                case PlaybackServerState.Failed:
                    _status.Text = "Error: " + _server.Error;
                    break;
            }
        }

        /// <summary>
        /// Unlocks the connect window and writes vatSys's saved login back, then disconnects vatSys
        /// from the playback server, stops it and restores the local entry. The login is written
        /// back first, so what vatSys saves when it notices the disconnect is the controller's own.
        /// </summary>
        private void StopServer()
        {
            _connectWindowLock?.Dispose();
            _connectWindowLock = null;
            _driver.Clear();
            _speedPatch?.SetSpeed(1);
            _alertPatch?.SetSuppressed(false);
            _server?.Dispose();
            _server = null;
            _offering = false;
            ShowControls();
            var restoreEntry = _restoreEntry;
            _restoreEntry = null;
            restoreEntry?.Invoke();
        }

        private void Guard(Action action)
        {
            WindowLayout.Guard(_status, action);
        }
    }
}
