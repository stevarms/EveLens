// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EveLens.Common.Enumerations.CCPAPI;
using EveLens.Common.Events;
using EveLens.Common.Models;
using EveLens.Common.Services;
using EveLens.Common.ViewModels;
using EveLens.Common.ViewModels.Planetary;

namespace EveLens.Avalonia.Views.CharacterMonitor
{
    public partial class CharacterPlanetaryView : UserControl
    {
        private IDisposable? _coloniesUpdatedSub;
        private IDisposable? _layoutUpdatedSub;
        private long _characterId;
        private PlanetaryOverviewViewModel? _viewModel;

        public CharacterPlanetaryView()
        {
            InitializeComponent();
            LocalizeUI();
        }

        private void LocalizeUI()
        {
            EnableTitle.Text = Loc.Get("ListView.EnablePlanetary");
            EnableSubtext.Text = Loc.Get("ListView.EnableToFetch");
            EnableBtn.Content = Loc.Get("ListView.EnablePlanetaryBtn");
            ScopeTitle.Text = Loc.Get("ListView.ScopeNotAuthorized");
            ScopeSubtext.Text = Loc.Get("ListView.ScopeNotAuthorizedDesc");
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);

            _coloniesUpdatedSub ??= AppServices.EventAggregator?.Subscribe<CharacterPlanetaryColoniesUpdatedEvent>(
                evt => Dispatcher.UIThread.Post(() => OnDataUpdated(evt.Character)));
            _layoutUpdatedSub ??= AppServices.EventAggregator?.Subscribe<CharacterPlanetaryLayoutUpdatedEvent>(
                evt => Dispatcher.UIThread.Post(() => OnDataUpdated(evt.Character)));

            LoadData();
        }

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            if (_viewModel != null && DataContext is Character)
                LoadData();
        }

        private void LoadData()
        {
            Character? character = DataContext as Character
                ?? (DataContext as ObservableCharacter)?.Character;
            if (character == null)
            {
                var parent = this.FindAncestorOfType<CharacterMonitorView>();
                character = (parent?.DataContext as ObservableCharacter)?.Character
                    ?? parent?.DataContext as Character;
            }
            if (character == null) return;

            _characterId = character.CharacterID;

            var parentView = this.FindAncestorOfType<CharacterMonitorView>();
            var oc = parentView?.DataContext as ObservableCharacter;
            if (oc != null && !oc.IsEndpointEnabled(ESIAPICharacterMethods.PlanetaryColonies))
            {
                EnablePrompt.IsVisible = true;
                ScopePrompt.IsVisible = false;
                DataContent.IsVisible = false;
                return;
            }
            EnablePrompt.IsVisible = false;

            if (oc != null && !oc.HasScopeFor(ESIAPICharacterMethods.PlanetaryColonies))
            {
                ScopePrompt.IsVisible = true;
                DataContent.IsVisible = false;
                return;
            }
            ScopePrompt.IsVisible = false;
            DataContent.IsVisible = true;

            _viewModel ??= new PlanetaryOverviewViewModel();
            if (_viewModel.Character != character)
                _viewModel.Character = character;
            else
                _viewModel.Refresh();

            ColoniesList.ItemsSource = _viewModel.Colonies;
            DataContext = _viewModel;

            EmptyState.IsVisible = _viewModel.Colonies.Count == 0;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _coloniesUpdatedSub?.Dispose();
            _coloniesUpdatedSub = null;
            _layoutUpdatedSub?.Dispose();
            _layoutUpdatedSub = null;
            _viewModel?.Dispose();
            _viewModel = null;

            base.OnDetachedFromVisualTree(e);
        }

        private void OnEnableEndpoint(object? sender, RoutedEventArgs e)
        {
            var parentView = this.FindAncestorOfType<CharacterMonitorView>();
            var oc = parentView?.DataContext as ObservableCharacter;
            oc?.EnableEndpoint(ESIAPICharacterMethods.PlanetaryColonies);
            LoadData();
        }

        private void OnDataUpdated(Character? character)
        {
            if (character?.CharacterID != _characterId) return;

            if (_viewModel != null)
            {
                _viewModel.Refresh();
                ColoniesList.ItemsSource = _viewModel.Colonies;
                EmptyState.IsVisible = _viewModel.Colonies.Count == 0;
            }
        }
    }
}
