// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System.Collections.Generic;
using EveLens.Common;
using EveLens.Common.Models;
using EveLens.Common.Services;
using EveLens.Tests.TestDoubles;
using FluentAssertions;
using Xunit;

namespace EveLens.Tests.Services
{
    /// <summary>
    /// Verifies that new characters inherit the user's global "default enabled endpoints"
    /// list, so the user doesn't have to gear-menu each endpoint on 36 characters.
    /// Ensures the seed is additive, idempotent, and safely ignores non-enum entries.
    /// </summary>
    [Collection("AppServices")]
    public class EsiEndpointDefaultsServiceTests
    {
        private static CCPCharacter MakeCharacter(long id, string name)
            => new CCPCharacter(new CharacterIdentity(id, name), new NullCharacterServices());

        private static void ResetDefaults(params string[] endpoints)
        {
            EveLens.Common.Settings.DefaultEnabledEndpoints.Clear();
            foreach (var e in endpoints)
                EveLens.Common.Settings.DefaultEnabledEndpoints.Add(e);
        }

        [Fact]
        public void SeedNewCharacter_WithNoDefaults_LeavesEndpointListEmpty()
        {
            ResetDefaults();
            var character = MakeCharacter(2001, "Empty Defaults");

            EsiEndpointDefaultsService.SeedNewCharacter(character);

            character.UISettings.EnabledEndpoints.Should().BeEmpty();
        }

        [Fact]
        public void SeedNewCharacter_EnablesEachDefault()
        {
            ResetDefaults("PlanetaryColonies", "AssetList", "IndustryJobs");
            var character = MakeCharacter(2002, "PI Player");

            EsiEndpointDefaultsService.SeedNewCharacter(character);

            character.UISettings.EnabledEndpoints.Should().BeEquivalentTo(new[]
            {
                "PlanetaryColonies", "AssetList", "IndustryJobs"
            });
        }

        [Fact]
        public void SeedNewCharacter_Idempotent_DoesNotDuplicateExisting()
        {
            ResetDefaults("PlanetaryColonies");
            var character = MakeCharacter(2003, "Already Has It");
            character.UISettings.EnabledEndpoints.Add("PlanetaryColonies");

            EsiEndpointDefaultsService.SeedNewCharacter(character);

            character.UISettings.EnabledEndpoints.Should().ContainSingle()
                .Which.Should().Be("PlanetaryColonies");
        }

        [Fact]
        public void SeedNewCharacter_LeavesExistingNonDefaultEndpointsAlone()
        {
            // Additive: seeding must not remove endpoints the user enabled
            // per-character that aren't in the defaults list.
            ResetDefaults("PlanetaryColonies");
            var character = MakeCharacter(2004, "Custom Endpoints");
            character.UISettings.EnabledEndpoints.Add("MailMessages");

            EsiEndpointDefaultsService.SeedNewCharacter(character);

            character.UISettings.EnabledEndpoints.Should().BeEquivalentTo(new[]
            {
                "MailMessages", "PlanetaryColonies"
            });
        }

        [Fact]
        public void SeedNewCharacter_SkipsUnknownEndpointStrings()
        {
            // Defensive: settings files can carry stale/typo entries from a
            // prior version. Unrecognised names silently no-op.
            ResetDefaults("PlanetaryColonies", "NotAThing", "BogusEndpoint");
            var character = MakeCharacter(2005, "Unknown Strings");

            EsiEndpointDefaultsService.SeedNewCharacter(character);

            character.UISettings.EnabledEndpoints.Should().ContainSingle()
                .Which.Should().Be("PlanetaryColonies");
        }

        [Fact]
        public void SeedNewCharacter_SkipsCoreEndpointsInDefaultsList()
        {
            // Core endpoints (Skills, CharacterSheet, etc.) are always-on and
            // must not appear in EnabledEndpoints. If a user's defaults list
            // somehow contains one, it's silently dropped.
            ResetDefaults("Skills", "CharacterSheet", "PlanetaryColonies");
            var character = MakeCharacter(2006, "Core In Defaults");

            EsiEndpointDefaultsService.SeedNewCharacter(character);

            character.UISettings.EnabledEndpoints.Should().ContainSingle()
                .Which.Should().Be("PlanetaryColonies");
        }

        [Fact]
        public void SeedNewCharacter_NullCharacter_DoesNotThrow()
        {
            ResetDefaults("PlanetaryColonies");
            var act = () => EsiEndpointDefaultsService.SeedNewCharacter(null!);
            act.Should().NotThrow();
        }
    }
}
