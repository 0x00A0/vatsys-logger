// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

namespace VatsysLogger.Core
{
    /// <summary>The privacy policy the controller agrees to before audio is recorded.</summary>
    internal static class PrivacyPolicy
    {
        /// <summary>
        /// The version line of <c>PRIVACY.txt</c>. Raised together with it whenever the policy
        /// text changes, so the controller is asked again.
        /// </summary>
        public const int CurrentVersion = 1;
    }
}
