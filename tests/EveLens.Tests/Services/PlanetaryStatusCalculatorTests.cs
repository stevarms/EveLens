// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using EveLens.Common.Constants;
using EveLens.Common.Enumerations;
using EveLens.Common.Services;
using FluentAssertions;
using Xunit;

namespace EveLens.Tests.Services
{
    public class PlanetaryStatusCalculatorTests
    {
        private static readonly DateTime Now = new DateTime(2026, 7, 7, 12, 0, 0, DateTimeKind.Utc);

        // Any ECU type ID works — calculator only checks membership in DBConstants.EcuTypeIDs.
        private const int ExtractorTypeID = DBConstants.BarrenExtractorControlUnit;

        // An arbitrary non-extractor TypeID. The calculator doesn't look this up
        // beyond the ECU membership test and the caller-supplied IsStoragePin flag.
        private const int NonExtractorTypeID = 2524; // Barren Command Center

        private const long ColonyA = 40000001L;
        private const long ColonyB = 40000002L;
        private const long ColonyC = 40000003L;

        private static PinInput Extractor(long colonyId, PlanetaryPinState state, TimeSpan? remaining = null)
            => PlanetaryStatusCalculator.CreatePinInput(
                colonyId: colonyId,
                typeId: ExtractorTypeID,
                state: state,
                expiryTime: Now + (remaining ?? TimeSpan.FromDays(1)));

        private static PinInput Storage(long colonyId, double contentVolume, double cargoCapacity)
            => PlanetaryStatusCalculator.CreatePinInput(
                colonyId: colonyId,
                typeId: NonExtractorTypeID,
                state: PlanetaryPinState.None,
                expiryTime: DateTime.MinValue,
                contentVolume: contentVolume,
                cargoCapacity: cargoCapacity,
                isStoragePin: true);

        private static PlanetaryStatusSummary Compute(params PinInput[] inputs)
            => PlanetaryStatusCalculator.ComputeCore(inputs, Now);

        [Fact]
        public void NoPins_ReturnsNoneSeverity_HasAnyColoniesFalse()
        {
            var summary = Compute();

            summary.Severity.Should().Be(PlanetaryStatusSeverity.None);
            summary.HasAnyColonies.Should().BeFalse();
            summary.Label.Should().BeEmpty();
        }

        [Fact]
        public void SixColoniesAllRunning_ReturnsGreen_Label6Running()
        {
            // Two extractors per colony, all extracting healthy — should render as
            // "6 running" (colonies) not "12 running" (pins).
            var inputs = new List<PinInput>();
            for (long id = ColonyA; id < ColonyA + 6; id++)
            {
                inputs.Add(Extractor(id, PlanetaryPinState.Extracting, TimeSpan.FromDays(1)));
                inputs.Add(Extractor(id, PlanetaryPinState.Extracting, TimeSpan.FromDays(2)));
            }

            var summary = PlanetaryStatusCalculator.ComputeCore(inputs, Now);

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Green);
            summary.RunningColonies.Should().Be(6);
            summary.Label.Should().Be("6 running");
        }

        [Fact]
        public void OneColonyWithIdleExtractor_ReturnsRed_Label1Idle()
        {
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromDays(1)),
                Extractor(ColonyA, PlanetaryPinState.Idle),
                Extractor(ColonyB, PlanetaryPinState.Extracting, TimeSpan.FromDays(1)));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Red);
            summary.IdleColonies.Should().Be(1);
            summary.RunningColonies.Should().Be(1);
            summary.Label.Should().Be("1 idle");
        }

        [Fact]
        public void ColonyWithAnyIdle_NotCountedAsRunning()
        {
            // User's rule: "if any extractors are stopped on a colony it should
            // show as not running." One idle + one running in the same colony
            // means the colony is idle, not partially running.
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Idle),
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromDays(1)));

            summary.IdleColonies.Should().Be(1);
            summary.RunningColonies.Should().Be(0);
            summary.Severity.Should().Be(PlanetaryStatusSeverity.Red);
        }

        [Fact]
        public void ColonyWithFullStorage_NotCountedAsRunning()
        {
            // Same rule for storage: full silo demotes the colony out of "running".
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromDays(1)),
                Storage(ColonyA, contentVolume: 9800, cargoCapacity: 10000));

            summary.StorageFullColonies.Should().Be(1);
            summary.RunningColonies.Should().Be(0);
            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
        }

        [Fact]
        public void TwoIdleColoniesOneEndingSoonColony_RedWinsOverYellow_Label2Idle()
        {
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Idle),
                Extractor(ColonyB, PlanetaryPinState.Idle),
                Extractor(ColonyC, PlanetaryPinState.Extracting, TimeSpan.FromHours(2)));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Red);
            summary.IdleColonies.Should().Be(2);
            summary.EndingSoonColonies.Should().Be(1);
            summary.Label.Should().Be("2 idle");
        }

        [Fact]
        public void OneColonyEndingSoon_ReturnsYellow_Label1EndingSoon()
        {
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromDays(1)),
                Extractor(ColonyB, PlanetaryPinState.Extracting, TimeSpan.FromHours(2)));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
            summary.EndingSoonColonies.Should().Be(1);
            summary.RunningColonies.Should().Be(1);
            summary.Label.Should().Be("1 ending soon");
        }

        [Fact]
        public void OneColonyWithStorageAt96Percent_ReturnsYellow_Label1StorageFull()
        {
            var summary = Compute(Storage(ColonyA, contentVolume: 9600, cargoCapacity: 10000));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
            summary.StorageFullColonies.Should().Be(1);
            summary.Label.Should().Be("1 storage full");
        }

        [Fact]
        public void StorageAt94Percent_NotFlagged()
        {
            // Below-threshold storage + no extractors → nothing surfaceable.
            var summary = Compute(Storage(ColonyA, contentVolume: 9400, cargoCapacity: 10000));

            summary.StorageFullColonies.Should().Be(0);
            summary.Severity.Should().Be(PlanetaryStatusSeverity.None);
            summary.HasAnyColonies.Should().BeFalse();
        }

        [Fact]
        public void StorageAt95Percent_Flagged_BoundaryInclusive()
        {
            var summary = Compute(Storage(ColonyA, contentVolume: 9500, cargoCapacity: 10000));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
            summary.StorageFullColonies.Should().Be(1);
        }

        [Fact]
        public void IdleColonyBeatsStorageFullColony_LabelReflectsIdle()
        {
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Idle),
                Storage(ColonyB, contentVolume: 9800, cargoCapacity: 10000));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Red);
            summary.IdleColonies.Should().Be(1);
            summary.StorageFullColonies.Should().Be(1);
            summary.Label.Should().Be("1 idle");
        }

        [Fact]
        public void SameColonyWithEndingSoonAndFullStorage_CountedInBoth_YellowTierPicksLarger()
        {
            // One colony has both a soon-to-expire extractor and a full silo.
            // Also a second colony with just full storage. Ending-soon count = 1,
            // storage-full count = 2, storage-full wins the label.
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromHours(1)),
                Storage(ColonyA, contentVolume: 9800, cargoCapacity: 10000),
                Storage(ColonyB, contentVolume: 9900, cargoCapacity: 10000));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
            summary.EndingSoonColonies.Should().Be(1);
            summary.StorageFullColonies.Should().Be(2);
            summary.Label.Should().Be("2 storage full");
        }

        [Fact]
        public void EndingSoonEqualsStorageFull_PrefersEndingSoonLabel()
        {
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromHours(1)),
                Storage(ColonyB, contentVolume: 9800, cargoCapacity: 10000));

            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
            summary.EndingSoonColonies.Should().Be(1);
            summary.StorageFullColonies.Should().Be(1);
            summary.Label.Should().Be("1 ending soon");
        }

        [Fact]
        public void ZeroCargoCapacityStorage_NotFlagged()
        {
            // Defensive: never divide by zero. Missing capacity data → skip.
            var summary = Compute(Storage(ColonyA, contentVolume: 5000, cargoCapacity: 0));

            summary.StorageFullColonies.Should().Be(0);
            summary.HasAnyColonies.Should().BeFalse();
        }

        [Fact]
        public void NonEcuNonStoragePins_ColonyNotCounted()
        {
            // A factory or basic industrial facility — present but not counted.
            var factory = PlanetaryStatusCalculator.CreatePinInput(
                colonyId: ColonyA,
                typeId: NonExtractorTypeID,
                state: PlanetaryPinState.None,
                expiryTime: DateTime.MinValue);

            var summary = Compute(factory);

            summary.RunningColonies.Should().Be(0);
            summary.HasAnyColonies.Should().BeFalse();
        }

        [Fact]
        public void ExtractingWithExpiryPastNow_TreatedAsEndingSoon_NotIdle()
        {
            // State drives the classification, not the wall clock. A pin whose
            // ExpiryTime is in the past but State is still Extracting counts as
            // ending soon (until the model re-derives state on next fetch).
            var summary = Compute(Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromHours(-1)));

            summary.EndingSoonColonies.Should().Be(1);
            summary.IdleColonies.Should().Be(0);
            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
        }

        [Fact]
        public void EndingSoonThreshold_JustUnderSixHours_Flagged()
        {
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromHours(5.99)));

            summary.EndingSoonColonies.Should().Be(1);
            summary.Severity.Should().Be(PlanetaryStatusSeverity.Yellow);
        }

        [Fact]
        public void EndingSoonThreshold_ExactlySixHours_TreatedAsRunning()
        {
            // Threshold is `< 6h`, so exactly 6h is still healthy.
            var summary = Compute(
                Extractor(ColonyA, PlanetaryPinState.Extracting, TimeSpan.FromHours(6)));

            summary.EndingSoonColonies.Should().Be(0);
            summary.RunningColonies.Should().Be(1);
            summary.Severity.Should().Be(PlanetaryStatusSeverity.Green);
        }

        [Fact]
        public void ComputeForCharacter_NullCharacter_ReturnsEmpty()
        {
            var summary = PlanetaryStatusCalculator.ComputeForCharacter(null, Now);

            summary.HasAnyColonies.Should().BeFalse();
            summary.Severity.Should().Be(PlanetaryStatusSeverity.None);
        }
    }
}
