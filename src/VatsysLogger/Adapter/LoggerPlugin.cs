// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.ComponentModel.Composition;
using System.Windows.Forms;
using vatsys;
using vatsys.Plugin;
using VatsysLogger.Core;
using VatsysLogger.Internals;

namespace VatsysLogger
{
    [Export(typeof(IPlugin))]
    public sealed class LoggerPlugin : IPlugin
    {
        private const string MenuName = "Logger";

        private readonly SettingsFile _settingsFile = new SettingsFile();
        private readonly ConnectionRecorder _recorder;
        private PlaybackWindow _playbackWindow;
        private SavedRecordingWindow _savedRecordingWindow;

        public string Name => PluginInfo.DisplayName;

        public LoggerPlugin()
        {
            _recorder = new ConnectionRecorder(OnRecordingSaved, () => _playbackWindow?.IsOffering == true);

            var settings = _settingsFile.Load();
            _recorder.Enabled = settings.RecordConnections;
            _recorder.AudioEnabled = settings.RecordsAudio(PrivacyPolicy.CurrentVersion);

            try
            {
                AddMenu();
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("Could not start: " + ex.Message);
            }

            try
            {
                _recorder.Start();
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("Recording could not start: " + ex.Message);
            }

            // Looked up now so a missing target is reported at start, not at first use.
            VatsysInternals.Playback.TryGet(out _);
        }

        public void OnFDRUpdate(FDP2.FDR updated)
        {
        }

        public void OnRadarTrackUpdate(RDP.RadarTrack updated)
        {
        }

        private void AddMenu()
        {
            var version = typeof(LoggerPlugin).Assembly.GetName().Version.ToString(3);
            AddMenuItem(new ToolStripMenuItem(PluginInfo.DisplayName + " " + version) { Enabled = false });

            var record = new ToolStripMenuItem("Record connections") { CheckOnClick = true, Checked = _recorder.Enabled };
            record.CheckedChanged += OnRecordConnectionsChanged;
            AddMenuItem(record);

            var playback = new ToolStripMenuItem("Playback");
            playback.Click += OnPlaybackClicked;
            AddMenuItem(playback);
        }

        private static void AddMenuItem(ToolStripMenuItem item)
        {
            MMI.AddCustomMenuItem(new CustomToolStripMenuItem(
                CustomToolStripMenuItemWindowType.Main,
                CustomToolStripMenuItemCategory.Custom,
                item)
            {
                CustomCategoryName = MenuName,
            });
        }

        /// <summary>Runs on the GUI thread. The change applies from the next connect.</summary>
        private void OnRecordConnectionsChanged(object sender, EventArgs e)
        {
            try
            {
                var on = ((ToolStripMenuItem)sender).Checked;
                _recorder.Enabled = on;
                // Read first: the file holds other settings that must stay as they are.
                var settings = _settingsFile.Load();
                settings.RecordConnections = on;
                _settingsFile.Save(settings);
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("The recording setting could not change: " + ex.Message);
            }
        }

        /// <summary>Runs on the recording writer thread once the file is closed.</summary>
        private void OnRecordingSaved(string path)
        {
            try
            {
                MMI.InvokeOnGUI(() => ShowSavedRecording(path));
            }
            catch (Exception)
            {
                // vatSys is closing; there is no window to show.
            }
        }

        /// <summary>Runs on the GUI thread. One window, showing the latest recording.</summary>
        private void ShowSavedRecording(string path)
        {
            try
            {
                if (_savedRecordingWindow == null || _savedRecordingWindow.IsDisposed)
                {
                    _savedRecordingWindow = new SavedRecordingWindow();
                }

                _savedRecordingWindow.ShowRecording(path);
                WindowLayout.ShowOrBringForward(_savedRecordingWindow);
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("The recording was saved to " + path + " but its window could not open: " + ex.Message);
            }
        }

        private void OnPlaybackClicked(object sender, EventArgs e)
        {
            try
            {
                if (_playbackWindow == null || _playbackWindow.IsDisposed)
                {
                    _playbackWindow = new PlaybackWindow();
                }

                WindowLayout.ShowOrBringForward(_playbackWindow);
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("Playback could not open: " + ex.Message);
            }
        }
    }
}
