// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using EveLens.Common.Services;

namespace EveLens.Avalonia.Converters
{
    /// <summary>
    /// Converts a <see cref="PlanetaryStatusSeverity"/> value to the theme
    /// brush used for status dots and text on the PI tab. Falls back to the
    /// disabled-text brush when the severity has no meaningful colour.
    /// </summary>
    public sealed class PlanetaryStatusColorConverter : IValueConverter
    {
        public static readonly PlanetaryStatusColorConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not PlanetaryStatusSeverity severity)
                return Brushes.Gray;

            string key = severity switch
            {
                PlanetaryStatusSeverity.Red => "EveErrorRedBrush",
                PlanetaryStatusSeverity.Yellow => "EveWarningYellowBrush",
                PlanetaryStatusSeverity.Green => "EveSuccessGreenBrush",
                _ => "EveTextDisabledBrush",
            };

            return Application.Current?.FindResource(key) as IBrush ?? Brushes.Gray;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException("PlanetaryStatusColorConverter is one-way only.");
    }

    /// <summary>
    /// Converts an extractor row's state flags (Idle / EndingSoon / Running) to
    /// the same theme brush palette. Bound via the row's <c>IsIdle</c>,
    /// <c>EndingSoon</c>, and <c>IsRunning</c> flags in a MultiBinding-free
    /// pipeline: the AXAML picks whichever flag matches, we mirror the enum.
    /// </summary>
    public sealed class ExtractorStatusColorConverter : IValueConverter
    {
        public static readonly ExtractorStatusColorConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not EveLens.Common.ViewModels.Planetary.ExtractorRow row)
                return Brushes.Gray;

            string key;
            if (row.IsIdle) key = "EveErrorRedBrush";
            else if (row.EndingSoon) key = "EveWarningYellowBrush";
            else if (row.IsRunning) key = "EveSuccessGreenBrush";
            else key = "EveTextDisabledBrush";

            return Application.Current?.FindResource(key) as IBrush ?? Brushes.Gray;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException("ExtractorStatusColorConverter is one-way only.");
    }

    /// <summary>
    /// Maps a planet type name (e.g. "Plasma", "Lava", "Planet (Ice)") to a
    /// muted background brush for the colony card. Accepts either the trimmed
    /// form or the SDE's "Planet (X)" wrapper. Falls back to a neutral dark
    /// slate when the type isn't recognised.
    /// </summary>
    public sealed class PlanetTypeBackgroundConverter : IValueConverter
    {
        public static readonly PlanetTypeBackgroundConverter Instance = new();

        // Colours picked to be dark and low-saturation so text stays readable
        // on top. They evoke each planet type without competing with content.
        private static readonly IBrush Barren    = new SolidColorBrush(Color.Parse("#FF3A2E1E")); // dusty brown
        private static readonly IBrush Gas       = new SolidColorBrush(Color.Parse("#FF3B3520")); // pale ochre
        private static readonly IBrush Ice       = new SolidColorBrush(Color.Parse("#FF1E2E3A")); // frosty blue
        private static readonly IBrush Lava      = new SolidColorBrush(Color.Parse("#FF3E1E1E")); // dark red
        private static readonly IBrush Oceanic   = new SolidColorBrush(Color.Parse("#FF1E323A")); // teal
        private static readonly IBrush Plasma    = new SolidColorBrush(Color.Parse("#FF2E1E3A")); // deep violet
        private static readonly IBrush Storm     = new SolidColorBrush(Color.Parse("#FF262E3E")); // slate
        private static readonly IBrush Temperate = new SolidColorBrush(Color.Parse("#FF1E3A2A")); // muted green
        private static readonly IBrush Fallback  = new SolidColorBrush(Color.Parse("#FF20242C"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            string s = value as string ?? string.Empty;
            // Accept "Planet (Plasma)" and "Plasma" alike.
            const string prefix = "Planet (";
            if (s.StartsWith(prefix, StringComparison.Ordinal) && s.EndsWith(")", StringComparison.Ordinal))
                s = s.Substring(prefix.Length, s.Length - prefix.Length - 1);

            return s.ToLowerInvariant() switch
            {
                "barren" => Barren,
                "gas" => Gas,
                "ice" => Ice,
                "lava" => Lava,
                "oceanic" => Oceanic,
                "plasma" => Plasma,
                "storm" => Storm,
                "temperate" => Temperate,
                _ => Fallback,
            };
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException("PlanetTypeBackgroundConverter is one-way only.");
    }

    /// <summary>
    /// Converts a storage row's <c>IsFull</c> flag to yellow (full) or the
    /// standard secondary text brush (not full).
    /// </summary>
    public sealed class StorageFullColorConverter : IValueConverter
    {
        public static readonly StorageFullColorConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool full = value is bool b && b;
            string key = full ? "EveWarningYellowBrush" : "EveTextSecondaryBrush";
            return Application.Current?.FindResource(key) as IBrush ?? Brushes.Gray;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException("StorageFullColorConverter is one-way only.");
    }
}
