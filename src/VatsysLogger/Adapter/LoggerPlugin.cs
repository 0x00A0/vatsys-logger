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

        public string Name => PluginInfo.DisplayName;

        public LoggerPlugin()
        {
            try
            {
                AddMenu();
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("Could not start: " + ex.Message);
            }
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
    }
}
