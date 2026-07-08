// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using EveLens.Common.Enumerations;
using EveLens.Common.Services;
using EveLens.Common.ViewModels.Planetary;
using FluentAssertions;
using Xunit;

namespace EveLens.Tests.ViewModels.Planetary
{
    public class ExtractorRowTests
    {
        private static readonly DateTime Now = new DateTime(2026, 7, 7, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Running_WithDaysLeft_StatusReadsRunning()
        {
            var row = new ExtractorRow(
                productName: "Aqueous Liquids",
                state: PlanetaryPinState.Extracting,
                expiryTime: Now + TimeSpan.FromDays(2) + TimeSpan.FromHours(14),
                quantityPerCycle: 10340,
                cycleTime: TimeSpan.FromMinutes(30),
                endingSoon: false);

            row.IsRunning.Should().BeTrue();
            row.StatusText.Should().StartWith("Running · ").And.Contain("left");
        }

        [Fact]
        public void EndingSoon_StatusFlagsEndingSoon()
        {
            var row = new ExtractorRow(
                productName: "Base Metals",
                state: PlanetaryPinState.Extracting,
                expiryTime: DateTime.UtcNow + TimeSpan.FromHours(3),
                quantityPerCycle: 8120,
                cycleTime: TimeSpan.FromMinutes(30),
                endingSoon: true);

            row.StatusText.Should().StartWith("Ending soon · ");
        }

        [Fact]
        public void Idle_StatusPromptsRestart()
        {
            var row = new ExtractorRow("Aqueous Liquids", PlanetaryPinState.Idle,
                Now, 0, TimeSpan.Zero, endingSoon: false);

            row.IsIdle.Should().BeTrue();
            row.StatusText.Should().Be("Idle — restart required");
        }

        [Fact]
        public void CycleText_FormatsQuantityAndCycleTime()
        {
            var row = new ExtractorRow("X", PlanetaryPinState.Extracting,
                Now, 10340, TimeSpan.FromMinutes(30), false);

            row.CycleText.Should().Be("10,340 / 30min");
        }

        [Fact]
        public void CycleText_EmptyWhenCycleUnknown()
        {
            var row = new ExtractorRow("X", PlanetaryPinState.Idle,
                Now, 0, TimeSpan.Zero, false);

            row.CycleText.Should().BeEmpty();
        }
    }

    public class StorageRowTests
    {
        [Fact]
        public void FillRatio_ComputedFromVolumeAndCapacity()
        {
            var row = new StorageRow("Launchpad", "Aqueous Liquids",
                contentQuantity: 8540, contentVolume: 4270, cargoCapacity: 10000, isFull: false);

            row.FillRatio.Should().BeApproximately(0.427, 0.001);
        }

        [Fact]
        public void FillRatio_ZeroWhenCapacityUnknown_NoDivideByZero()
        {
            var row = new StorageRow("Storage Facility", "X",
                100, contentVolume: 500, cargoCapacity: 0, isFull: false);

            row.FillRatio.Should().Be(0.0);
        }

        [Fact]
        public void VolumeText_ShowsBothWhenCapacityKnown()
        {
            var row = new StorageRow("Launchpad", "X", 1, 4200, 10000, false);

            row.VolumeText.Should().Be("4,200 m³ / 10,000 m³ (42%)");
        }

        [Fact]
        public void VolumeText_ShowsJustVolumeWhenCapacityUnknown()
        {
            var row = new StorageRow("Launchpad", "X", 1, 4200, 0, false);

            row.VolumeText.Should().Be("4,200 m³");
        }

        [Fact]
        public void ContentText_ShowsNameAndQuantity()
        {
            var row = new StorageRow("Launchpad", "Aqueous Liquids", 8540, 4270, 10000, false);

            row.ContentText.Should().Be("Aqueous Liquids × 8,540");
        }

        [Fact]
        public void ContentText_EmptyWhenNothingStored()
        {
            var row = new StorageRow("Launchpad", "", 0, 0, 10000, false);

            row.ContentText.Should().Be("empty");
        }
    }

    public class ColonySummaryTests
    {
        [Fact]
        public void Header_IncludesPlanetTypeAndSystem()
        {
            var s = new ColonySummary(
                planetId: 40000001,
                planetName: "Aurohunen VII",
                planetTypeName: "Barren",
                solarSystemName: "Nirbhi",
                severity: PlanetaryStatusSeverity.Green,
                statusLabel: "Running",
                extractors: Array.Empty<ExtractorRow>(),
                storage: Array.Empty<StorageRow>());

            s.Header.Should().Be("Aurohunen VII · Barren · Nirbhi");
        }

        [Fact]
        public void Header_OmitsTypeWhenBlank()
        {
            var s = new ColonySummary(1, "X VII", "", "System", PlanetaryStatusSeverity.None, "",
                Array.Empty<ExtractorRow>(), Array.Empty<StorageRow>());

            s.Header.Should().Be("X VII · System");
        }

        [Fact]
        public void Header_UnknownPlanetName_FallsBackToSystemAndTrimsPlanetTypeWrapper()
        {
            // SDE geography file ships without planet entries, so PlanetName
            // arrives as "Unknown" and PlanetTypeName as "Planet (Plasma)".
            var s = new ColonySummary(40000001, "Unknown", "Planet (Plasma)", "Maurasi",
                PlanetaryStatusSeverity.Green, "Running",
                Array.Empty<ExtractorRow>(), Array.Empty<StorageRow>());

            s.Header.Should().Be("Maurasi · Plasma");
        }

        [Fact]
        public void Header_UnknownPlanet_MissingType_ShowsSystemAlone()
        {
            var s = new ColonySummary(1, "Unknown", "", "Maurasi",
                PlanetaryStatusSeverity.None, "",
                Array.Empty<ExtractorRow>(), Array.Empty<StorageRow>());

            s.Header.Should().Be("Maurasi");
        }
    }
}
