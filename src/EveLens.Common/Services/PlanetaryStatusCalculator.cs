// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using EveLens.Common.Constants;
using EveLens.Common.Data;
using EveLens.Common.Enumerations;
using EveLens.Common.Models;

namespace EveLens.Common.Services
{
    /// <summary>
    /// Summarises the Planetary Interaction health of a character for the
    /// character overview card. Distinguishes extractors that need attention
    /// (idle, expiring soon) from storage pins that are near capacity.
    /// </summary>
    public enum PlanetaryStatusSeverity
    {
        None,
        Green,
        Yellow,
        Red,
    }

    /// <summary>
    /// Immutable summary of a character's PI state, produced by
    /// <see cref="PlanetaryStatusCalculator"/>. All counts are at the colony
    /// (planet) level — one colony contributes 1 to whichever bucket it falls
    /// into, regardless of how many extractor or storage pins it has.
    /// </summary>
    public readonly struct PlanetaryStatusSummary
    {
        public PlanetaryStatusSummary(
            PlanetaryStatusSeverity severity,
            int idleColonies,
            int endingSoonColonies,
            int storageFullColonies,
            int runningColonies,
            bool hasAnyColonies,
            string label)
        {
            Severity = severity;
            IdleColonies = idleColonies;
            EndingSoonColonies = endingSoonColonies;
            StorageFullColonies = storageFullColonies;
            RunningColonies = runningColonies;
            HasAnyColonies = hasAnyColonies;
            Label = label ?? string.Empty;
        }

        public PlanetaryStatusSeverity Severity { get; }

        /// <summary>Colonies with at least one idle extractor.</summary>
        public int IdleColonies { get; }

        /// <summary>
        /// Colonies (not counted as idle) with at least one extractor within
        /// the <see cref="PlanetaryStatusCalculator.EndingSoonThreshold"/>.
        /// </summary>
        public int EndingSoonColonies { get; }

        /// <summary>
        /// Colonies (not counted as idle) with at least one storage pin at
        /// <see cref="PlanetaryStatusCalculator.StorageFullThreshold"/> capacity.
        /// </summary>
        public int StorageFullColonies { get; }

        /// <summary>
        /// Colonies healthy across the board — at least one extractor still
        /// running and no idle/ending-soon/storage-full triggers.
        /// </summary>
        public int RunningColonies { get; }

        /// <summary>
        /// True when the character has at least one colony worth surfacing.
        /// When false the overview view should render nothing.
        /// </summary>
        public bool HasAnyColonies { get; }

        /// <summary>
        /// Pre-formatted label reflecting the winning severity tier, e.g.
        /// "2 idle" / "1 ending soon" / "6 running".
        /// </summary>
        public string Label { get; }

        public static PlanetaryStatusSummary Empty { get; } =
            new PlanetaryStatusSummary(PlanetaryStatusSeverity.None, 0, 0, 0, 0, false, string.Empty);
    }

    /// <summary>
    /// Lightweight description of a PI pin used by
    /// <see cref="PlanetaryStatusCalculator.ComputeCore"/>. Exists so tests can
    /// exercise the calculator without constructing a full
    /// <see cref="PlanetaryPin"/> object graph.
    /// </summary>
    internal readonly struct PinInput
    {
        public PinInput(long colonyId, int typeId, PlanetaryPinState state, DateTime expiryTime,
            double contentVolume, double cargoCapacity, bool isStoragePin)
        {
            ColonyId = colonyId;
            TypeID = typeId;
            State = state;
            ExpiryTime = expiryTime;
            ContentVolume = contentVolume;
            CargoCapacity = cargoCapacity;
            IsStoragePin = isStoragePin;
        }

        /// <summary>Stable identifier that groups pins into a colony (typically the planet ID).</summary>
        public long ColonyId { get; }
        public int TypeID { get; }
        public PlanetaryPinState State { get; }
        public DateTime ExpiryTime { get; }
        public double ContentVolume { get; }
        public double CargoCapacity { get; }
        public bool IsStoragePin { get; }
    }

    /// <summary>
    /// Pure computation that classifies a character's PI state for the
    /// overview card indicator. All counts are at the colony level so the
    /// label matches the user's mental model ("6 planets running" not
    /// "12 extractor pins running"). Stateless; the view maps the resulting
    /// severity to a theme brush and renders the label.
    /// </summary>
    public static class PlanetaryStatusCalculator
    {
        /// <summary>
        /// Extractor cycles ending within this window are flagged as "ending
        /// soon" (yellow).
        /// </summary>
        public static readonly TimeSpan EndingSoonThreshold = TimeSpan.FromHours(6);

        /// <summary>
        /// Storage/launchpad pins whose contents fill this fraction of their
        /// cargo capacity are flagged as "storage full" (yellow).
        /// </summary>
        public static readonly double StorageFullThreshold = 0.95;

        // SDE group names for pins that act as storage endpoints. Names match
        // the actual plural forms emitted by the SDE items file. Command
        // Center ("Command Centers") is intentionally excluded — its capacity
        // is small and not user-managed for output routing.
        private static readonly HashSet<string> StorageGroupNames =
            new HashSet<string>(StringComparer.Ordinal) { "Storage Facilities", "Spaceports" };

        private static readonly EveProperty? CapacityProperty =
            StaticProperties.GetPropertyByID(DBConstants.CargoCapacityPropertyID);

        /// <summary>
        /// Compute the PI status summary for a character. Safe for null
        /// characters and characters without ESI data — returns
        /// <see cref="PlanetaryStatusSummary.Empty"/>.
        /// </summary>
        public static PlanetaryStatusSummary ComputeForCharacter(CCPCharacter? ccp, DateTime utcNow)
        {
            if (ccp == null || ccp.PlanetaryColonies == null)
                return PlanetaryStatusSummary.Empty;

            var inputs = new List<PinInput>();
            foreach (var colony in ccp.PlanetaryColonies)
            {
                foreach (var pin in colony.Pins)
                    inputs.Add(ToInput(colony.PlanetID, pin));
            }

            return ComputeCore(inputs, utcNow);
        }

        internal static PlanetaryStatusSummary ComputeCore(IEnumerable<PinInput> inputs, DateTime utcNow)
        {
            if (inputs == null)
                return PlanetaryStatusSummary.Empty;

            // Group pins by colony and reduce each colony to a single classification.
            var colonyStates = new Dictionary<long, ColonyAccumulator>();
            foreach (var input in inputs)
            {
                if (!colonyStates.TryGetValue(input.ColonyId, out var acc))
                    acc = new ColonyAccumulator();

                bool isExtractor = DBConstants.EcuTypeIDs.Contains(input.TypeID);
                if (isExtractor)
                {
                    if (input.State == PlanetaryPinState.Idle)
                    {
                        acc.HasIdle = true;
                    }
                    else if (input.State == PlanetaryPinState.Extracting)
                    {
                        var remaining = input.ExpiryTime - utcNow;
                        if (remaining < EndingSoonThreshold)
                            acc.HasEndingSoon = true;
                        else
                            acc.HasRunning = true;
                    }
                }

                if (input.IsStoragePin && input.CargoCapacity > 0.0)
                {
                    double ratio = input.ContentVolume / input.CargoCapacity;
                    if (ratio >= StorageFullThreshold)
                        acc.HasStorageFull = true;
                }

                colonyStates[input.ColonyId] = acc;
            }

            if (colonyStates.Count == 0)
                return PlanetaryStatusSummary.Empty;

            int idleColonies = 0, endingSoonColonies = 0, storageFullColonies = 0, runningColonies = 0;

            foreach (var acc in colonyStates.Values)
            {
                if (acc.HasIdle)
                {
                    idleColonies++;
                    continue;
                }

                // A yellow colony can be counted in both ending-soon and storage-full;
                // the label picks the larger bucket. This mirrors how a user thinks
                // about it — "1 colony needs attention" for two different reasons.
                bool yellow = false;
                if (acc.HasEndingSoon) { endingSoonColonies++; yellow = true; }
                if (acc.HasStorageFull) { storageFullColonies++; yellow = true; }
                if (yellow) continue;

                if (acc.HasRunning)
                    runningColonies++;
            }

            PlanetaryStatusSeverity severity;
            string label;

            if (idleColonies > 0)
            {
                severity = PlanetaryStatusSeverity.Red;
                label = $"{idleColonies} idle";
            }
            else if (endingSoonColonies > 0 || storageFullColonies > 0)
            {
                severity = PlanetaryStatusSeverity.Yellow;
                // Larger count wins; on tie, prefer "ending soon" (deterministic).
                if (endingSoonColonies >= storageFullColonies)
                    label = $"{endingSoonColonies} ending soon";
                else
                    label = $"{storageFullColonies} storage full";
            }
            else if (runningColonies > 0)
            {
                severity = PlanetaryStatusSeverity.Green;
                label = $"{runningColonies} running";
            }
            else
            {
                // Colonies exist but no extractors and no storage worth
                // surfacing (all factory/basic-industrial pins, or storage
                // with zero capacity data). Hide the indicator.
                return PlanetaryStatusSummary.Empty;
            }

            return new PlanetaryStatusSummary(
                severity, idleColonies, endingSoonColonies, storageFullColonies, runningColonies,
                hasAnyColonies: true, label);
        }

        private static PinInput ToInput(long colonyId, PlanetaryPin pin)
        {
            bool isStorage = false;
            double capacity = 0.0;

            var item = StaticItems.GetItemByID(pin.TypeID);
            if (item != null && item.GroupName != null && StorageGroupNames.Contains(item.GroupName))
            {
                isStorage = true;
                if (CapacityProperty != null)
                    capacity = CapacityProperty.GetNumericValue(item);
            }

            return new PinInput(
                colonyId: colonyId,
                typeId: pin.TypeID,
                state: pin.State,
                expiryTime: pin.ExpiryTime,
                contentVolume: pin.ContentVolume,
                cargoCapacity: capacity,
                isStoragePin: isStorage);
        }

        /// <summary>
        /// Test-only helper for constructing <see cref="PinInput"/> instances
        /// without exposing the internal record shape to production callers.
        /// </summary>
        internal static PinInput CreatePinInput(
            long colonyId, int typeId, PlanetaryPinState state, DateTime expiryTime,
            double contentVolume = 0.0, double cargoCapacity = 0.0, bool isStoragePin = false)
            => new PinInput(colonyId, typeId, state, expiryTime, contentVolume, cargoCapacity, isStoragePin);

        // Mutable accumulator used inside ComputeCore. Not exposed externally.
        private struct ColonyAccumulator
        {
            public bool HasIdle;
            public bool HasEndingSoon;
            public bool HasStorageFull;
            public bool HasRunning;
        }
    }
}
