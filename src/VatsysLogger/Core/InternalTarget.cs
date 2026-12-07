// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;

namespace VatsysLogger.Core
{
    /// <summary>
    /// One non-public vatSys member that a feature depends on. It is looked up once.
    /// When it cannot be found the feature stays off and the controller is told once.
    /// </summary>
    internal sealed class InternalTarget<T> where T : class
    {
        private readonly object _gate = new object();
        private readonly string _feature;
        private readonly Func<T> _resolve;
        private readonly Action<string> _report;
        private bool _resolved;
        private T _value;

        /// <param name="feature">The feature that needs this target, as the controller knows it.</param>
        /// <param name="resolve">Finds the target. Returns null when it is not there.</param>
        /// <param name="report">Tells the controller that the feature is off.</param>
        public InternalTarget(string feature, Func<T> resolve, Action<string> report)
        {
            _feature = feature;
            _resolve = resolve;
            _report = report;
        }

        public bool TryGet(out T value)
        {
            lock (_gate)
            {
                if (!_resolved)
                {
                    _resolved = true;
                    try
                    {
                        _value = _resolve();
                    }
                    catch (Exception)
                    {
                        _value = null;
                    }

                    if (_value == null)
                    {
                        try
                        {
                            _report(_feature + " is off: this vatSys version does not have what it needs.");
                        }
                        catch (Exception)
                        {
                            // Nothing may travel back into vatSys.
                        }
                    }
                }

                value = _value;
                return value != null;
            }
        }
    }
}
