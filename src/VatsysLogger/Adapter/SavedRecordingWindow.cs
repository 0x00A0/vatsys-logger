// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Diagnostics;
using System.IO;
using vatsys;

namespace VatsysLogger
{
    /// <summary>
    /// Asks, after a connection ends, whether to keep its recording. Keep leaves the file where
    /// it is; Discard deletes it. Closing the window without choosing keeps the file. The
    /// recording's audio file, when it has one, goes the same way.
    /// </summary>
    internal sealed class SavedRecordingWindow : BaseForm
    {
        private const int ClientWidth = 400;

        private readonly TextLabel _file;
        private readonly TextLabel _status;
        private string _recordingPath = string.Empty;

        public SavedRecordingWindow()
        {
            const int m = WindowLayout.Margin;
            const int row = WindowLayout.RowHeight;
            const int textWidth = ClientWidth - (2 * m);
            const int buttonsY = m + (2 * row) + m;
            const int statusY = buttonsY + WindowLayout.ButtonHeight + 6;

            WindowLayout.FixedDialog(this, "Recording", "VatsysLoggerRecordingSaved", ClientWidth, statusY + row + 6);

            WindowLayout.Line(this, m, m, textWidth, "Keep this recording?");
            _file = WindowLayout.Line(this, m, m + row, textWidth);
            var keep = WindowLayout.Button(this, m, buttonsY, 100, "Keep");
            var discard = WindowLayout.Button(this, m + 108, buttonsY, 100, "Discard");
            var openFolder = WindowLayout.Button(this, m + 216, buttonsY, 130, "Open folder");
            _status = WindowLayout.Line(this, m, statusY, textWidth);

            keep.Click += (s, e) => Guard(Close);
            discard.Click += (s, e) => Guard(Discard);
            openFolder.Click += (s, e) => Guard(OpenFolder);
        }

        /// <summary>Shows the recording at this full path.</summary>
        public void ShowRecording(string path)
        {
            _recordingPath = path;
            _file.Text = Path.GetFileName(path);
            _status.Text = string.Empty;
        }

        /// <summary>Deletes the recording shown, at the controller's request, and closes the window.</summary>
        private void Discard()
        {
            if (File.Exists(_recordingPath))
            {
                File.Delete(_recordingPath);
            }

            var audioPath = AudioFileWriter.PathFor(_recordingPath);
            if (File.Exists(audioPath))
            {
                File.Delete(audioPath);
            }

            Close();
        }

        /// <summary>Opens the recording's folder in Explorer with the file selected.</summary>
        private void OpenFolder()
        {
            var path = _recordingPath;
            if (File.Exists(path))
            {
                Process.Start("explorer.exe", "/select,\"" + path + "\"")?.Dispose();
                return;
            }

            var folder = Path.GetDirectoryName(path);
            if (Directory.Exists(folder))
            {
                Process.Start("explorer.exe", "\"" + folder + "\"")?.Dispose();
                return;
            }

            _status.Text = "The folder no longer exists.";
        }

        private void Guard(Action action)
        {
            WindowLayout.Guard(_status, action);
        }
    }
}
