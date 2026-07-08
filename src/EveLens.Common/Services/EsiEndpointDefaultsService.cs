// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using EveLens.Common.Constants;
using EveLens.Common.Enumerations.CCPAPI;
using EveLens.Common.Models;

namespace EveLens.Common.Services
{
    /// <summary>
    /// Applies the global ESI endpoint defaults list
    /// (<see cref="Settings.DefaultEnabledEndpoints"/>) to characters.
    /// Existed to solve the "36 characters, one endpoint toggle per character"
    /// problem — set defaults once in Settings > ESI, seed every future
    /// character automatically, and hit "Apply to all" to fix the existing ones.
    /// </summary>
    /// <remarks>
    /// Behaviour is strictly additive: this service only turns endpoints ON.
    /// It never disables an endpoint a user has explicitly enabled per-character.
    /// Fixing enabled-but-not-in-defaults is a manual per-character concern.
    /// </remarks>
    public static class EsiEndpointDefaultsService
    {
        /// <summary>
        /// Seeds a newly-created character's <c>UISettings.EnabledEndpoints</c>
        /// with the current global defaults. Safe to call before the character
        /// has been added to the collection or wired to a QueryOrchestrator —
        /// the scheduler will pick up the endpoint list on its next tick.
        /// Idempotent: skips endpoints already enabled.
        /// </summary>
        public static void SeedNewCharacter(Character character)
        {
            if (character?.UISettings == null)
                return;

            foreach (var method in ResolveDefaults())
            {
                string name = method.ToString();
                if (!character.UISettings.EnabledEndpoints.Contains(name))
                    character.UISettings.EnabledEndpoints.Add(name);
            }
        }

        /// <summary>
        /// Enables every default endpoint on every currently-monitored character
        /// via each character's QueryOrchestrator. Additive: existing enabled
        /// endpoints not in the defaults list are left untouched. Returns the
        /// number of (character, endpoint) pairs that were newly enabled.
        /// </summary>
        public static int ApplyToAllCharacters()
        {
            var defaults = ResolveDefaults();
            if (defaults.Count == 0)
                return 0;

            int newlyEnabled = 0;
            foreach (var character in AppServices.Characters)
            {
                if (character is not CCPCharacter ccp)
                    continue;

                var orchestrator = ccp.QueryOrchestrator;
                if (orchestrator == null)
                    continue;

                foreach (var method in defaults)
                {
                    string name = method.ToString();
                    if (ccp.UISettings.EnabledEndpoints.Contains(name))
                        continue;

                    orchestrator.EnableEndpoint(method);
                    newlyEnabled++;
                }
            }

            return newlyEnabled;
        }

        /// <summary>
        /// Parses <see cref="Settings.DefaultEnabledEndpoints"/> into strongly-
        /// typed method values, silently skipping unknown or core entries.
        /// (Core endpoints are always on and can't be defaulted.)
        /// </summary>
        private static IReadOnlyList<ESIAPICharacterMethods> ResolveDefaults()
        {
            var list = new List<ESIAPICharacterMethods>();
            foreach (var name in Settings.DefaultEnabledEndpoints)
            {
                if (!Enum.TryParse<ESIAPICharacterMethods>(name, out var method))
                    continue;
                if (EndpointClassification.IsCore(method))
                    continue;
                list.Add(method);
            }
            return list;
        }
    }
}
