// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Piccasa
{
    static class ViewerTheme
    {
        internal enum Preference { System, Light, Dark }
        const string Preferences = @"HKEY_CURRENT_USER\Software\Piccasa\Preferences";
        const string WindowsTheme = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        internal static readonly Brush Canvas = Brush(24, 25, 28);
        internal static readonly Brush Surface = Brush(37, 39, 43);
        internal static readonly Brush Edge = Brush(80, 83, 90);
        internal static readonly Brush Ink = Brush(239, 240, 243);
        internal static readonly Brush Accent = Brush(126, 175, 244);

        internal static Brush Brush(byte red, byte green, byte blue)
        {
            var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
            brush.Freeze();
            return brush;
        }

        static int ReadSetting(string key, string name, int fallback)
        {
            try { return Registry.GetValue(key, name, fallback) as int? ?? fallback; }
            catch (System.Security.SecurityException) { return fallback; }
            catch (UnauthorizedAccessException) { return fallback; }
            catch (IOException) { return fallback; }
        }

        internal static Preference ReadPreference()
        {
            int value = ReadSetting(Preferences, "ViewerTheme", 0);
            return value == (int)Preference.Light || value == (int)Preference.Dark
                ? (Preference)value : Preference.System;
        }

        internal static void SavePreference(Preference preference)
        {
            try { Registry.SetValue(Preferences, "ViewerTheme", (int)preference, RegistryValueKind.DWord); }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        internal static bool IsDark(Preference preference)
        {
            return preference == Preference.Dark ||
                (preference == Preference.System && ReadSetting(WindowsTheme, "AppsUseLightTheme", 1) == 0);
        }

        internal static void ApplyMenu(ContextMenu menu, bool dark)
        {
            if (dark) {
                menu.Background = Surface;
                menu.Foreground = Ink;
                menu.BorderBrush = Edge;
            } else {
                menu.ClearValue(Control.BackgroundProperty);
                menu.ClearValue(Control.ForegroundProperty);
                menu.ClearValue(Control.BorderBrushProperty);
            }
            foreach (MenuItem item in menu.Items) {
                if (dark) item.Foreground = Ink;
                else item.ClearValue(Control.ForegroundProperty);
            }
        }

        internal static void ApplyTitleBar(Window window, bool dark)
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            const uint defaultColor = 0xffffffff;
            const int captionColor = 35, textColor = 36;
            uint background = dark ? 0x001c1918 : defaultColor;
            uint foreground = dark ? 0x00f3f0ef : defaultColor;
            if (DwmSetWindowAttribute(handle, captionColor, ref background, sizeof(uint)) >= 0) {
                DwmSetWindowAttribute(handle, textColor, ref foreground, sizeof(uint));
                return;
            }

            // Windows 10 draws the native caption using the immersive dark flag.
            const int immersiveDarkMode = 20, legacyImmersiveDarkMode = 19;
            uint enabled = dark ? 1u : 0u;
            if (DwmSetWindowAttribute(handle, immersiveDarkMode, ref enabled, sizeof(uint)) < 0 &&
                DwmSetWindowAttribute(handle, legacyImmersiveDarkMode, ref enabled, sizeof(uint)) < 0) return;
            const uint refreshFrame = 0x0037; // FRAMECHANGED | NOACTIVATE | NOZORDER | NOMOVE | NOSIZE
            SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, refreshFrame);
            // Refresh the cached caption colors without changing the active window.
            const uint nonClientActivate = 0x0086;
            SendMessage(handle, nonClientActivate, window.IsActive ? IntPtr.Zero : new IntPtr(1), IntPtr.Zero);
            SendMessage(handle, nonClientActivate, window.IsActive ? new IntPtr(1) : IntPtr.Zero, IntPtr.Zero);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref uint value, int size);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    }
}
