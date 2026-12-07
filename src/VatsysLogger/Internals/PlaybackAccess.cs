// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Reflection;
using RossCarlson.Vatsim.Network;
using vatsys;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The members behind <see cref="VatsysInternals.Playback"/>, looked up once: the connect window
    /// (<see cref="ConnectWindowMembers"/>), vatSys's local server entry, and the login vatSys
    /// holds and saves.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Local server entry: vatSys connects to it through the non-public static fields
    /// <c>Network.LocalServerFriendlyName</c> and <c>Network.LocalServerURL</c>; the address
    /// must be a bare IP and vatSys always uses port 6809 on it.
    /// </para>
    /// <para>
    /// Login: vatSys keeps it in two places. <c>Network.Connect</c> sets <c>Network</c>'s
    /// <c>callsign</c>, <c>password</c>, <c>facility</c> and <c>serverIp</c> from the connect
    /// window; the window sets <c>range</c> and <c>controllerInfo</c> as soon as its range and
    /// controller-info fields change, which they do when the callsign field changes. The window
    /// fills its fields from these when it is shown or after a disconnect. On every disconnect
    /// <c>Network.Disconnect</c> copies them into <c>vatsys.Properties.Settings.Default</c>
    /// (<c>Callsign</c>, <c>Password</c> encrypted, <c>Facility</c>, <c>Range</c>,
    /// <c>Server</c>, <c>ControllerInfo</c>), and vatSys saves those settings to disk when it
    /// closes. <c>Disconnect</c> also saves real name, CID and rating, which come from the
    /// controller's own fields and are not changed by a playback login. Both places are copied
    /// and written back; the password is copied as an opaque value and never read for anything else.
    /// </para>
    /// </remarks>
    internal sealed class PlaybackAccess
    {
        private FieldInfo _localName;
        private FieldInfo _localAddress;
        private FieldInfo _network;
        private FieldInfo[] _staticLogin;
        private FieldInfo[] _instanceLogin;
        private FieldInfo _serverIp;
        private PropertyInfo _settings;
        private PropertyInfo[] _savedLogin;

        public static PlaybackAccess Resolve()
        {
            var settingsType = typeof(Network).Assembly.GetType("vatsys.Properties.Settings");
            var access = new PlaybackAccess
            {
                ConnectWindow = ConnectWindowMembers.Resolve(),
                _localName = Field(typeof(Network).GetField("LocalServerFriendlyName", HiddenStatic), typeof(string)),
                _localAddress = VatsysInternals.LocalServerAddress,
                _network = VatsysInternals.NetworkInstance,
                _staticLogin = new[]
                {
                    Field(typeof(Network).GetField("callsign", HiddenStatic), typeof(string)),
                    Field(typeof(Network).GetField("facility", HiddenStatic), typeof(NetworkFacility)),
                },
                _instanceLogin = new[]
                {
                    Field(typeof(Network).GetField("password", HiddenInstance), typeof(string)),
                    Field(typeof(Network).GetField("range", HiddenInstance), typeof(int)),
                    Field(typeof(Network).GetField("controllerInfo", HiddenInstance), typeof(string[])),
                },
                _serverIp = Field(typeof(Network).GetField("serverIp", HiddenStatic), typeof(string)),
                _settings = settingsType?.GetProperty("Default", PublicStatic),
                _savedLogin = new[]
                {
                    Property(settingsType?.GetProperty("Callsign", PublicInstance), typeof(string)),
                    Property(settingsType?.GetProperty("Password", PublicInstance), typeof(string)),
                    Property(settingsType?.GetProperty("Facility", PublicInstance), typeof(int)),
                    Property(settingsType?.GetProperty("Range", PublicInstance), typeof(int)),
                    Property(settingsType?.GetProperty("Server", PublicInstance), typeof(string)),
                    Property(settingsType?.GetProperty("ControllerInfo", PublicInstance), typeof(string[])),
                },
            };

            var found = access.ConnectWindow != null
                && access._localName != null && access._localAddress != null
                && access._network != null
                && Array.TrueForAll(access._staticLogin, f => f != null)
                && Array.TrueForAll(access._instanceLogin, f => f != null)
                && access._serverIp != null
                && access._settings != null && access._settings.CanRead && access._settings.PropertyType == settingsType
                && Array.TrueForAll(access._savedLogin, p => p != null);
            return found ? access : null;
        }

        /// <summary>The connect window's members.</summary>
        public ConnectWindowMembers ConnectWindow { get; private set; }

        /// <summary>
        /// Offers a server through vatSys's local server entry, also in a connect window that
        /// already exists, and returns what puts the original state back. If any step fails,
        /// what was changed is put back first. Call on the GUI thread, and the returned action too.
        /// </summary>
        public Action OfferServer(string name, string address)
        {
            var originalName = (string)_localName.GetValue(null);
            var originalAddress = (string)_localAddress.GetValue(null);
            try
            {
                _localName.SetValue(null, name);
                _localAddress.SetValue(null, address);
                ConnectWindow.Current()?.ShowLocalEntry(name);
            }
            catch (Exception)
            {
                try
                {
                    Withdraw(name, originalName, originalAddress);
                }
                catch (Exception)
                {
                    // The first failure is the one to report.
                }

                throw;
            }

            return () => Withdraw(name, originalName, originalAddress);
        }

        /// <summary>
        /// Copies the login vatSys holds and has saved, and returns what writes it back. The
        /// copy lives only in the returned action, which may run more than once.
        /// </summary>
        public Action CopySavedLogin()
        {
            var network = _network.GetValue(null) ?? throw new InvalidOperationException("vatSys has no network yet.");
            var settings = _settings.GetValue(null) ?? throw new InvalidOperationException("vatSys has no settings yet.");
            var writes = new List<Action>();
            foreach (var field in _staticLogin)
            {
                writes.Add(CopyOf(field.GetValue(null), value => field.SetValue(null, value)));
            }

            foreach (var field in _instanceLogin)
            {
                writes.Add(CopyOf(field.GetValue(network), value => field.SetValue(network, value)));
            }

            foreach (var property in _savedLogin)
            {
                writes.Add(CopyOf(property.GetValue(settings), value => property.SetValue(settings, value)));
            }

            // Last: while it is the playback address, no new copy is taken.
            writes.Add(CopyOf(_serverIp.GetValue(null), value => _serverIp.SetValue(null, value)));
            return () => WriteEach(writes);
        }

        /// <summary>Puts the connect window and the two fields back; the fields even when the window fails.</summary>
        private void Withdraw(string offeredName, string originalName, string originalAddress)
        {
            try
            {
                ConnectWindow.Current()?.HideLocalEntry(offeredName, originalName, !string.IsNullOrEmpty(originalAddress));
            }
            finally
            {
                _localName.SetValue(null, originalName);
                _localAddress.SetValue(null, originalAddress);
            }
        }

        /// <summary>
        /// Keeps a value and returns what writes it back. A controller-info array is copied,
        /// so vatSys never shares the array this copy keeps.
        /// </summary>
        private static Action CopyOf(object value, Action<object> write)
        {
            var kept = Own(value);
            return () => write(Own(kept));
        }

        private static object Own(object value)
        {
            return value is string[] lines ? lines.Clone() : value;
        }

        /// <summary>Tries every write, so one failure does not leave the others undone.</summary>
        private static void WriteEach(IEnumerable<Action> writes)
        {
            Exception failure = null;
            foreach (var write in writes)
            {
                try
                {
                    write();
                }
                catch (Exception ex)
                {
                    failure = failure ?? ex;
                }
            }

            if (failure != null)
            {
                throw new InvalidOperationException("Not every value could be written back: " + failure.Message, failure);
            }
        }
    }
}
