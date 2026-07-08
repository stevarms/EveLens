// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Linq;
using EveLens.Common.Constants;
using EveLens.Common.Data;
using EveLens.Common.Enumerations;
using EveLens.Common.Events;
using EveLens.Common.Models;
using EveLens.Common.Services;
using EveLens.Core.Interfaces;

namespace EveLens.Common.ViewModels.Planetary
{
    /// <summary>
    /// Row describing one extractor pin in a colony — what it's producing,
    /// whether it's still running, and how long is left.
    /// </summary>
    public sealed class ExtractorRow
    {
        public ExtractorRow(string productName, PlanetaryPinState state,
            DateTime expiryTime, int quantityPerCycle, TimeSpan cycleTime, bool endingSoon)
        {
            ProductName = productName ?? string.Empty;
            State = state;
            ExpiryTime = expiryTime;
            QuantityPerCycle = quantityPerCycle;
            CycleTime = cycleTime;
            EndingSoon = endingSoon;
        }

        public string ProductName { get; }
        public PlanetaryPinState State { get; }
        public DateTime ExpiryTime { get; }
        public int QuantityPerCycle { get; }
        public TimeSpan CycleTime { get; }
        public bool EndingSoon { get; }

        public bool IsRunning => State == PlanetaryPinState.Extracting;
        public bool IsIdle => State == PlanetaryPinState.Idle;

        /// <summary>
        /// Short human phrase for the row: "Running · 2d 14h left", "Ending soon · 3h 22m left",
        /// "Idle — restart required", or "Not extracting".
        /// </summary>
        public string StatusText
        {
            get
            {
                if (IsIdle) return "Idle — restart required";
                if (IsRunning)
                {
                    var remaining = ExpiryTime - DateTime.UtcNow;
                    string time = FormatRemaining(remaining);
                    return EndingSoon ? $"Ending soon · {time} left" : $"Running · {time} left";
                }
                return "Not extracting";
            }
        }

        /// <summary>
        /// Formatted cycle info: "10,340 / 30min" or empty when cycle time is unknown.
        /// </summary>
        public string CycleText => CycleTime > TimeSpan.Zero
            ? $"{QuantityPerCycle:N0} / {FormatCycle(CycleTime)}"
            : string.Empty;

        private static string FormatRemaining(TimeSpan span)
        {
            if (span.TotalDays >= 1)
                return $"{(int)span.TotalDays}d {span.Hours}h";
            if (span.TotalHours >= 1)
                return $"{(int)span.TotalHours}h {span.Minutes}m";
            if (span.TotalMinutes >= 1)
                return $"{(int)span.TotalMinutes}m";
            return "moments";
        }

        private static string FormatCycle(TimeSpan span)
        {
            if (span.TotalHours >= 1)
                return $"{(int)span.TotalHours}h";
            return $"{(int)span.TotalMinutes}min";
        }
    }

    /// <summary>
    /// Row describing one storage or launchpad pin — what type, what it holds,
    /// and how full it is.
    /// </summary>
    public sealed class StorageRow
    {
        public StorageRow(string pinTypeName, string contentTypeName,
            int contentQuantity, double contentVolume, double cargoCapacity, bool isFull)
        {
            PinTypeName = pinTypeName ?? string.Empty;
            ContentTypeName = contentTypeName ?? string.Empty;
            ContentQuantity = contentQuantity;
            ContentVolume = contentVolume;
            CargoCapacity = cargoCapacity;
            IsFull = isFull;
        }

        public string PinTypeName { get; }
        public string ContentTypeName { get; }
        public int ContentQuantity { get; }
        public double ContentVolume { get; }
        public double CargoCapacity { get; }
        public bool IsFull { get; }

        /// <summary>
        /// Ratio 0..1 (or higher if the model reports over-capacity). Returns 0 when
        /// cargo capacity is unknown so the bar renders empty rather than dividing by zero.
        /// </summary>
        public double FillRatio => CargoCapacity > 0.0 ? ContentVolume / CargoCapacity : 0.0;

        /// <summary>Human phrase: "4,200 m³ / 10,000 m³ (42%)".</summary>
        public string VolumeText => CargoCapacity > 0.0
            ? $"{ContentVolume:N0} m³ / {CargoCapacity:N0} m³ ({FillRatio * 100:F0}%)"
            : $"{ContentVolume:N0} m³";

        /// <summary>Content line: "Aqueous Liquids × 8,540" or empty when the pin holds nothing.</summary>
        public string ContentText => ContentQuantity > 0 && !string.IsNullOrEmpty(ContentTypeName)
            ? $"{ContentTypeName} × {ContentQuantity:N0}"
            : "empty";
    }

    /// <summary>
    /// Summary of one planetary colony — the atomic unit rendered on the PI tab.
    /// </summary>
    public sealed class ColonySummary
    {
        public ColonySummary(
            long planetId,
            string planetName,
            string planetTypeName,
            string solarSystemName,
            PlanetaryStatusSeverity severity,
            string statusLabel,
            IReadOnlyList<ExtractorRow> extractors,
            IReadOnlyList<StorageRow> storage)
        {
            PlanetId = planetId;
            PlanetName = planetName ?? string.Empty;
            PlanetTypeName = planetTypeName ?? string.Empty;
            SolarSystemName = solarSystemName ?? string.Empty;
            Severity = severity;
            StatusLabel = statusLabel ?? string.Empty;
            Extractors = extractors ?? Array.Empty<ExtractorRow>();
            Storage = storage ?? Array.Empty<StorageRow>();
        }

        public long PlanetId { get; }
        public string PlanetName { get; }
        public string PlanetTypeName { get; }
        public string SolarSystemName { get; }
        public PlanetaryStatusSeverity Severity { get; }
        public string StatusLabel { get; }
        public IReadOnlyList<ExtractorRow> Extractors { get; }
        public IReadOnlyList<StorageRow> Storage { get; }

        /// <summary>
        /// Header phrase for the colony card. Format is
        /// "{planet or system} · {type} · {system when different from planet name}".
        /// When the SDE doesn't know the planet name (the packaged geography
        /// file has no planet entries) we fall back to the system name +
        /// trimmed planet type — e.g. "Maurasi · Plasma".
        /// </summary>
        public string Header
        {
            get
            {
                string type = TrimPlanetTypeWrapper(PlanetTypeName);
                bool nameKnown = !string.IsNullOrEmpty(PlanetName)
                    && !string.Equals(PlanetName, "Unknown", StringComparison.OrdinalIgnoreCase);

                string primary = nameKnown ? PlanetName : (SolarSystemName ?? string.Empty);
                if (string.IsNullOrEmpty(primary)) primary = "Unknown planet";

                // Only include the system suffix when the primary label isn't already the system name.
                bool includeSystem = nameKnown && !string.IsNullOrEmpty(SolarSystemName);

                if (string.IsNullOrEmpty(type))
                    return includeSystem ? $"{primary} · {SolarSystemName}" : primary;

                return includeSystem
                    ? $"{primary} · {type} · {SolarSystemName}"
                    : $"{primary} · {type}";
            }
        }

        // "Planet (Plasma)" → "Plasma". Leaves other type strings alone.
        private static string TrimPlanetTypeWrapper(string type)
        {
            if (string.IsNullOrEmpty(type)) return string.Empty;
            const string prefix = "Planet (";
            if (type.StartsWith(prefix, StringComparison.Ordinal) && type.EndsWith(")", StringComparison.Ordinal))
                return type.Substring(prefix.Length, type.Length - prefix.Length - 1);
            return type;
        }
    }

    /// <summary>
    /// ViewModel backing the character monitor's PI tab. Emits one
    /// <see cref="ColonySummary"/> per colony, ordered worst-severity-first so
    /// items that need attention float to the top.
    /// </summary>
    public sealed class PlanetaryOverviewViewModel : CharacterViewModelBase
    {
        // SDE group names for PI pins that hold output commodities. Verified
        // against the actual SDE items file — the plural form is what the SDE
        // emits (single "Storage Facility" or "Launchpad" won't match).
        private static readonly HashSet<string> StorageGroupNames =
            new HashSet<string>(StringComparer.Ordinal) { "Storage Facilities", "Spaceports" };

        // Friendly display names for the pin type shown to the user.
        private static readonly Dictionary<string, string> StorageDisplayNames =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "Storage Facilities", "Storage Facility" },
                { "Spaceports", "Launchpad" },
            };

        private static readonly EveProperty? CapacityProperty =
            StaticProperties.GetPropertyByID(DBConstants.CargoCapacityPropertyID);

        private IReadOnlyList<ColonySummary> _colonies = Array.Empty<ColonySummary>();

        public PlanetaryOverviewViewModel(IEventAggregator eventAggregator, IDispatcher? dispatcher = null)
            : base(eventAggregator, dispatcher)
        {
            WireSubscriptions();
        }

        public PlanetaryOverviewViewModel() : base()
        {
            WireSubscriptions();
        }

        private void WireSubscriptions()
        {
            SubscribeForCharacter<CharacterPlanetaryColoniesUpdatedEvent>(_ => Refresh());
            SubscribeForCharacter<CharacterPlanetaryLayoutUpdatedEvent>(_ => Refresh());
        }

        /// <summary>Colonies for the current character, ordered worst-first.</summary>
        public IReadOnlyList<ColonySummary> Colonies
        {
            get => _colonies;
            private set => SetProperty(ref _colonies, value);
        }

        protected override void OnCharacterChanged() => Refresh();

        public void Refresh()
        {
            Colonies = BuildColonies(Character as CCPCharacter, DateTime.UtcNow);
        }

        internal static IReadOnlyList<ColonySummary> BuildColonies(CCPCharacter? ccp, DateTime utcNow)
        {
            if (ccp == null || ccp.PlanetaryColonies == null)
                return Array.Empty<ColonySummary>();

            var list = new List<ColonySummary>();
            foreach (var colony in ccp.PlanetaryColonies)
            {
                list.Add(BuildColony(colony, utcNow));
            }

            // Sort: worst severity first (Red > Yellow > Green > None), then by planet name.
            list.Sort((a, b) =>
            {
                int cmp = SeverityRank(b.Severity).CompareTo(SeverityRank(a.Severity));
                if (cmp != 0) return cmp;
                return string.Compare(a.PlanetName, b.PlanetName, StringComparison.OrdinalIgnoreCase);
            });

            return list;
        }

        private static int SeverityRank(PlanetaryStatusSeverity s) => s switch
        {
            PlanetaryStatusSeverity.Red => 3,
            PlanetaryStatusSeverity.Yellow => 2,
            PlanetaryStatusSeverity.Green => 1,
            _ => 0,
        };

        private static ColonySummary BuildColony(PlanetaryColony colony, DateTime utcNow)
        {
            var extractors = new List<ExtractorRow>();
            var storage = new List<StorageRow>();
            bool hasIdle = false, hasEndingSoon = false, hasStorageFull = false, hasRunning = false;

            foreach (var pin in colony.Pins)
            {
                if (DBConstants.EcuTypeIDs.Contains(pin.TypeID))
                {
                    bool endingSoon = pin.State == PlanetaryPinState.Extracting
                        && (pin.ExpiryTime - utcNow) < PlanetaryStatusCalculator.EndingSoonThreshold;

                    if (pin.State == PlanetaryPinState.Idle) hasIdle = true;
                    else if (pin.State == PlanetaryPinState.Extracting)
                    {
                        if (endingSoon) hasEndingSoon = true;
                        else hasRunning = true;
                    }

                    string productName = !string.IsNullOrEmpty(pin.ContentTypeName)
                        ? pin.ContentTypeName
                        : pin.TypeName;

                    extractors.Add(new ExtractorRow(
                        productName: productName,
                        state: pin.State,
                        expiryTime: pin.ExpiryTime,
                        quantityPerCycle: pin.QuantityPerCycle,
                        cycleTime: TimeSpan.FromSeconds(pin.CycleTime),
                        endingSoon: endingSoon));
                }
                else
                {
                    // Storage/launchpad detection: look up the item's group name in the SDE.
                    var item = StaticItems.GetItemByID(pin.TypeID);
                    if (item != null && item.GroupName != null && StorageGroupNames.Contains(item.GroupName))
                    {
                        double capacity = CapacityProperty != null
                            ? CapacityProperty.GetNumericValue(item)
                            : 0.0;
                        double ratio = capacity > 0.0 ? pin.ContentVolume / capacity : 0.0;
                        bool isFull = ratio >= PlanetaryStatusCalculator.StorageFullThreshold;
                        if (isFull) hasStorageFull = true;

                        string displayType = StorageDisplayNames.TryGetValue(item.GroupName, out var friendly)
                            ? friendly
                            : item.GroupName;

                        storage.Add(new StorageRow(
                            pinTypeName: displayType,
                            contentTypeName: pin.ContentTypeName,
                            contentQuantity: pin.ContentQuantity,
                            contentVolume: pin.ContentVolume,
                            cargoCapacity: capacity,
                            isFull: isFull));
                    }
                }
            }

            // Order extractors: idle first (need attention), then ending-soon, then running.
            extractors.Sort((a, b) => ExtractorRank(b).CompareTo(ExtractorRank(a)));
            // Order storage: fullest first.
            storage.Sort((a, b) => b.FillRatio.CompareTo(a.FillRatio));

            var (severity, statusLabel) = ClassifyColony(hasIdle, hasEndingSoon, hasStorageFull, hasRunning);

            return new ColonySummary(
                planetId: colony.PlanetID,
                planetName: colony.PlanetName,
                planetTypeName: colony.PlanetTypeName,
                solarSystemName: colony.SolarSystem?.Name ?? string.Empty,
                severity: severity,
                statusLabel: statusLabel,
                extractors: extractors,
                storage: storage);
        }

        private static int ExtractorRank(ExtractorRow r)
        {
            if (r.IsIdle) return 3;
            if (r.EndingSoon) return 2;
            if (r.IsRunning) return 1;
            return 0;
        }

        private static (PlanetaryStatusSeverity, string) ClassifyColony(
            bool hasIdle, bool hasEndingSoon, bool hasStorageFull, bool hasRunning)
        {
            if (hasIdle)
                return (PlanetaryStatusSeverity.Red, "Idle — needs restart");
            if (hasEndingSoon && hasStorageFull)
                return (PlanetaryStatusSeverity.Yellow, "Ending soon · storage full");
            if (hasEndingSoon)
                return (PlanetaryStatusSeverity.Yellow, "Ending soon");
            if (hasStorageFull)
                return (PlanetaryStatusSeverity.Yellow, "Storage full");
            if (hasRunning)
                return (PlanetaryStatusSeverity.Green, "Running");
            return (PlanetaryStatusSeverity.None, "Idle");
        }
    }
}
