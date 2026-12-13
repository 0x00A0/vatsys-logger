// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.IO;
using vatsys;

namespace VatsysLogger
{
    /// <summary>
    /// Shows the privacy policy before audio is recorded for the first time, or after the policy
    /// changed. Agree tells the owner; Cancel, or closing the window, changes nothing.
    /// </summary>
    internal sealed class PrivacyConsentWindow : BaseForm
    {
        private const int ClientWidth = 680;
        private const int PolicyHeight = 360;
        private const string PolicyResource = "PRIVACY.txt";

        private readonly TextLabel _status;

        /// <param name="agreed">Called on the GUI thread when the controller agrees.</param>
        public PrivacyConsentWindow(Action agreed)
        {
            const int m = WindowLayout.Margin;
            const int row = WindowLayout.RowHeight;
            const int textWidth = ClientWidth - (2 * m);
            const int policyY = m + row;
            const int buttonsY = policyY + PolicyHeight + m;
            const int statusY = buttonsY + WindowLayout.ButtonHeight + 6;

            WindowLayout.FixedDialog(this, "Record audio", "VatsysLoggerPrivacyConsent", ClientWidth, statusY + row + 6);

            WindowLayout.Line(this, m, m, textWidth, "Audio holds other people's voices. Please read before you agree.");
            var policy = new ScrollingText(textWidth, PolicyHeight) { Location = new System.Drawing.Point(m, policyY) };
            Controls.Add(policy);
            var agree = WindowLayout.Button(this, m, buttonsY, 100, "Agree");
            var cancel = WindowLayout.Button(this, m + 108, buttonsY, 100, "Cancel");
            _status = WindowLayout.Line(this, m, statusY, textWidth);

            // Without the text there is nothing to agree to.
            agree.Enabled = false;
            WindowLayout.Guard(_status, () =>
            {
                policy.SetText(ReadPolicy());
                agree.Enabled = true;
            });

            agree.Click += (s, e) => WindowLayout.Guard(_status, () =>
            {
                agreed();
                Close();
            });
            cancel.Click += (s, e) => WindowLayout.Guard(_status, Close);
        }

        /// <summary>The policy text built into the plugin.</summary>
        private static string ReadPolicy()
        {
            using (var stream = typeof(PrivacyConsentWindow).Assembly.GetManifestResourceStream(PolicyResource))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException("The privacy policy is missing from the plugin.");
                }

                using (var reader = new StreamReader(stream))
                {
                    return reader.ReadToEnd();
                }
            }
        }
    }
}
