// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using EveLens.Avalonia.Converters;
using EveLens.Common;
using EveLens.Common.Models;
using EveLens.Common.Service;
using EveLens.Common.Services;
using EveLens.Common.SettingsObjects;

using EveLens.Common.SettingsObjects;
using EveLens.Avalonia.Services;
namespace EveLens.Avalonia.Views.Dialogs
{
    public partial class ManageGroupsWindow : Window
    {
        private static readonly string[] TagColors =
        {
            "#FF4A9EE8", "#FFE8A44A", "#FF6DBA6D", "#FFC75D5D",
            "#FFB07DC7", "#FF5DD5C7", "#FFE86DA4", "#FFA4C75D",
        };

        private CharacterGroupSettings? _expandedGroup;
        private IDisposable? _fontScaleSub;

        public ManageGroupsWindow()
        {
            InitializeComponent();
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            RebuildUI();

            // Rebuild when font scale changes so code-behind sizes update
            _fontScaleSub = AppServices.EventAggregator?.Subscribe<Common.Events.FontScaleChangedEvent>(
                _ => global::Avalonia.Threading.Dispatcher.UIThread.Post(RebuildUI));
        }

        protected override void OnClosed(EventArgs e)
        {
            _fontScaleSub?.Dispose();
            base.OnClosed(e);
        }

        private void RebuildUI()
        {
            try
            {
                BuildCharacterList();
                BuildGroupChips();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error rebuilding group UI: {ex}");
            }
        }

        #region Character List with Tags

        private void BuildCharacterList()
        {
            CharacterListPanel.Children.Clear();
            var allChars = AppServices.Characters.Where(c => c.Monitored).ToList();
            var groups = Settings.CharacterGroups;

            foreach (var character in allChars)
            {
                // Characters can now be in multiple groups; pass every match.
                var memberships = groups.Where(g => g.CharacterGuids.Contains(character.Guid)).ToList();
                CharacterListPanel.Children.Add(BuildCharacterRow(character, memberships));
            }

            // Load portraits after building
            Dispatcher.UIThread.Post(() => LoadPortraits(allChars),
                DispatcherPriority.Background);
        }

        private Border BuildCharacterRow(Character character, List<CharacterGroupSettings> currentGroups)
        {
            var row = new Border
            {
                Background = GetBrush("EveBackgroundMediumBrush"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 4),
                Margin = new Thickness(0, 1)
            };

            var grid = new Grid
            {
                ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto"),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            // Portrait (32x32)
            var portraitImage = new Image { Width = 32, Height = 32, Stretch = Stretch.UniformToFill };
            portraitImage.Tag = character.CharacterID;
            var portraitBorder = new Border
            {
                Width = 32, Height = 32,
                CornerRadius = new CornerRadius(4),
                ClipToBounds = true,
                Background = GetBrush("EveBackgroundDarkestBrush"),
                Child = portraitImage,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(portraitBorder, 0);
            grid.Children.Add(portraitBorder);

            // Name
            var nameText = new TextBlock
            {
                Text = character.Name,
                FontSize = FontScaleService.Body,
                Foreground = GetBrush("EveAccentPrimaryBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(nameText, 1);
            grid.Children.Add(nameText);

            // Tag area (right side) \u2014 one chip per group the character is in.
            var tagPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 4
            };

            foreach (var group in currentGroups)
                tagPanel.Children.Add(BuildGroupTag(group, character));

            // "+ Add" always visible \u2014 characters can be in multiple groups now.
            var addBtn = new Button
            {
                Content = currentGroups.Count == 0 ? "+ Assign" : "+",
                FontSize = currentGroups.Count == 0 ? 10 : 12,
                Padding = new Thickness(6, 2),
                CornerRadius = new CornerRadius(10),
                Background = Brushes.Transparent,
                Foreground = GetBrush("EveTextDisabledBrush"),
                BorderThickness = new Thickness(1),
                BorderBrush = GetBrush("EveTextDisabledBrush"),
                Cursor = new Cursor(StandardCursorType.Hand),
                Tag = character,
                [ToolTip.TipProperty] = "Add to groups (characters can be in multiple)",
                MinWidth = 0, MinHeight = 0
            };
            addBtn.Click += OnAddTagClick;
            tagPanel.Children.Add(addBtn);

            Grid.SetColumn(tagPanel, 2);
            grid.Children.Add(tagPanel);

            row.Child = grid;
            return row;
        }

        private Border BuildGroupTag(CharacterGroupSettings group, Character character)
        {
            int colorIndex = Settings.CharacterGroups.IndexOf(group) % TagColors.Length;
            var tagColor = Color.Parse(TagColors[colorIndex]);
            var bgColor = new Color(40, tagColor.R, tagColor.G, tagColor.B);

            var tagPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };

            tagPanel.Children.Add(new TextBlock
            {
                Text = group.Name,
                FontSize = FontScaleService.Small,
                Foreground = new SolidColorBrush(tagColor),
                VerticalAlignment = VerticalAlignment.Center
            });

            var removeBtn = new Button
            {
                Content = "\u2715",
                FontSize = FontScaleService.Tiny,
                Padding = new Thickness(2, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(tagColor),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = new Cursor(StandardCursorType.Hand),
                MinWidth = 0, MinHeight = 0,
                Tag = new GroupCharacterPair(group, character)
            };
            removeBtn.Click += OnRemoveTagClick;
            tagPanel.Children.Add(removeBtn);

            return new Border
            {
                Background = new SolidColorBrush(bgColor),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 4, 2),
                Child = tagPanel
            };
        }

        private void OnRemoveTagClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is not Button btn || btn.Tag is not GroupCharacterPair pair) return;
                pair.Group.CharacterGuids.Remove(pair.Character.Guid);
                Settings.Save();
                NotifyGroupsChanged();
                RebuildUI();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error removing tag: {ex}");
            }
        }

        private void OnAddTagClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is not Button btn || btn.Tag is not Character character) return;

                var groups = Settings.CharacterGroups;
                if (groups.Count == 0)
                {
                    // No groups exist yet — go straight to the new-group flow.
                    _ = CreateNewGroup();
                    return;
                }

                // Multi-select flyout — each row is a checkbox toggling that group
                // membership independently. Characters may belong to any number of groups.
                var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };
                var panel = new StackPanel { Spacing = 2, MinWidth = 200 };

                panel.Children.Add(new TextBlock
                {
                    Text = "Toggle group membership:",
                    FontSize = FontScaleService.Small,
                    Foreground = GetBrush("EveTextDisabledBrush"),
                    Margin = new Thickness(4, 2, 0, 4)
                });

                foreach (var group in groups)
                {
                    int colorIndex = groups.IndexOf(group) % TagColors.Length;
                    var tagColor = Color.Parse(TagColors[colorIndex]);
                    bool isMember = group.CharacterGuids.Contains(character.Guid);
                    var capturedGroup = group;

                    var check = new CheckBox
                    {
                        IsChecked = isMember,
                        Padding = new Thickness(4, 2),
                        Content = new TextBlock
                        {
                            Text = group.Name,
                            FontSize = FontScaleService.Body,
                            Foreground = new SolidColorBrush(tagColor)
                        }
                    };
                    check.IsCheckedChanged += (_, _) =>
                    {
                        SetCharacterGroupMembership(character, capturedGroup, check.IsChecked == true);
                    };
                    panel.Children.Add(check);
                }

                panel.Children.Add(new Separator { Margin = new Thickness(0, 2) });
                var newGroupBtn = new Button
                {
                    Content = "+ New Group...",
                    FontSize = FontScaleService.Small,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(8, 4),
                    Foreground = GetBrush("EveTextDisabledBrush"),
                    Cursor = new Cursor(StandardCursorType.Hand),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left
                };
                newGroupBtn.Click += async (_, _) =>
                {
                    flyout.Hide();
                    await CreateNewGroup();
                };
                panel.Children.Add(newGroupBtn);

                flyout.Content = panel;
                flyout.ShowAt(btn);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error showing group picker: {ex}");
            }
        }

        /// <summary>
        /// Adds or removes the character from exactly one group. Other group
        /// memberships are untouched — this is the additive operation that
        /// supports multi-group membership.
        /// </summary>
        private void SetCharacterGroupMembership(Character character, CharacterGroupSettings group, bool isMember)
        {
            try
            {
                bool contains = group.CharacterGuids.Contains(character.Guid);
                if (isMember && !contains)
                    group.CharacterGuids.Add(character.Guid);
                else if (!isMember && contains)
                    group.CharacterGuids.Remove(character.Guid);
                else
                    return;

                Settings.Save();
                NotifyGroupsChanged();
                RebuildUI();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error toggling group membership: {ex}");
            }
        }

        #endregion

        #region Portraits

        private async void LoadPortraits(List<Character> characters)
        {
            foreach (var character in characters)
            {
                try
                {
                    // Find the Image control by character ID tag
                    var image = FindPortraitImage(CharacterListPanel, character.CharacterID);
                    if (image == null) continue;

                    var drawingImage = await ImageService.GetCharacterImageAsync(character.CharacterID);
                    if (drawingImage != null)
                    {
                        var converted = DrawingImageToAvaloniaConverter.Instance.Convert(
                            drawingImage, typeof(Bitmap), null!, CultureInfo.InvariantCulture);
                        if (converted is Bitmap bitmap)
                            image.Source = bitmap;
                    }
                }
                catch
                {
                    // Portrait loading is best-effort
                }
            }
        }

        private static Image? FindPortraitImage(Panel panel, long characterId)
        {
            foreach (var child in panel.Children)
            {
                if (child is Border border && border.Child is Grid grid)
                {
                    foreach (var gridChild in grid.Children)
                    {
                        if (gridChild is Border pb && pb.Child is Image img &&
                            img.Tag is long id && id == characterId)
                            return img;
                    }
                }
            }
            return null;
        }

        #endregion

        #region Group Chips (bottom bar) + Reorder Panel

        private void BuildGroupChips()
        {
            GroupChipsPanel.Children.Clear();
            var groups = Settings.CharacterGroups;

            for (int i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                int colorIndex = i % TagColors.Length;
                var tagColor = Color.Parse(TagColors[colorIndex]);
                bool isExpanded = group == _expandedGroup;
                var bgColor = new Color((byte)(isExpanded ? 60 : 30), tagColor.R, tagColor.G, tagColor.B);
                int memberCount = group.CharacterGuids.Count;

                var chipContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };

                // Chevron
                chipContent.Children.Add(new TextBlock
                {
                    Text = isExpanded ? "\u25BE" : "\u25B8",
                    FontSize = FontScaleService.Small,
                    Foreground = new SolidColorBrush(tagColor),
                    VerticalAlignment = VerticalAlignment.Center
                });

                // Group name + count
                chipContent.Children.Add(new TextBlock
                {
                    Text = $"{group.Name} ({memberCount})",
                    FontSize = FontScaleService.Small,
                    Foreground = new SolidColorBrush(tagColor),
                    VerticalAlignment = VerticalAlignment.Center
                });

                // Rename icon
                var capturedGroup = group;
                var renameBtn = new Button
                {
                    Content = "\u270E",
                    FontSize = FontScaleService.Caption,
                    Padding = new Thickness(2, 0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = new SolidColorBrush(tagColor),
                    Opacity = 0.6,
                    Cursor = new Cursor(StandardCursorType.Hand),
                    MinWidth = 0, MinHeight = 0,
                    VerticalAlignment = VerticalAlignment.Center
                };
                renameBtn.Click += async (_, _) =>
                {
                    try
                    {
                        string? name = await ShowNameInputDialog("Rename Group", capturedGroup.Name);
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            capturedGroup.Name = name;
                            Settings.Save();
                            RebuildUI();
                        }
                    }
                    catch (Exception ex) { Debug.WriteLine($"Error renaming: {ex}"); }
                };
                chipContent.Children.Add(renameBtn);

                // Delete icon
                var deleteBtn = new Button
                {
                    Content = "\u2715",
                    FontSize = FontScaleService.Caption,
                    Padding = new Thickness(2, 0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = GetBrush("EveErrorRedBrush"),
                    Opacity = 0.6,
                    Cursor = new Cursor(StandardCursorType.Hand),
                    MinWidth = 0, MinHeight = 0,
                    VerticalAlignment = VerticalAlignment.Center
                };
                deleteBtn.Click += (_, _) =>
                {
                    try
                    {
                        if (_expandedGroup == capturedGroup) _expandedGroup = null;
                        Settings.CharacterGroups.Remove(capturedGroup);
                        Settings.Save();
                        NotifyGroupsChanged();
                        RebuildUI();
                    }
                    catch (Exception ex) { Debug.WriteLine($"Error deleting: {ex}"); }
                };
                chipContent.Children.Add(deleteBtn);

                var chip = new Button
                {
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(0),
                    Cursor = new Cursor(StandardCursorType.Hand),
                    Tag = group,
                    Content = new Border
                    {
                        Background = new SolidColorBrush(bgColor),
                        CornerRadius = new CornerRadius(12),
                        Padding = new Thickness(10, 3, 6, 3),
                        Margin = new Thickness(0, 0, 4, 4),
                        Child = chipContent
                    }
                };
                chip.Click += OnGroupChipClicked;
                GroupChipsPanel.Children.Add(chip);
            }

            if (groups.Count == 0)
            {
                GroupChipsPanel.Children.Add(new TextBlock
                {
                    Text = "No groups yet — click '+ New Group' to create one.",
                    FontSize = FontScaleService.Small,
                    Foreground = GetBrush("EveTextDisabledBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            BuildReorderPanel();
        }

        private void OnGroupChipClicked(object? sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not CharacterGroupSettings group) return;
            _expandedGroup = _expandedGroup == group ? null : group;
            BuildGroupChips();
        }

        private void BuildReorderPanel()
        {
            if (_expandedGroup == null)
            {
                ReorderPanel.IsVisible = false;
                return;
            }

            ReorderPanel.IsVisible = true;
            var group = _expandedGroup;
            var groups = Settings.CharacterGroups;
            int groupIndex = groups.IndexOf(group);

            int colorIndex = groupIndex % TagColors.Length;
            var tagColor = Color.Parse(TagColors[colorIndex]);
            ReorderTitle.Text = $"Reorder: {group.Name}";
            ReorderTitle.Foreground = new SolidColorBrush(tagColor);

            MoveGroupLeftBtn.IsEnabled = groupIndex > 0;
            MoveGroupRightBtn.IsEnabled = groupIndex < groups.Count - 1;

            ReorderMembersList.Children.Clear();
            var allChars = AppServices.Characters.Where(c => c.Monitored).ToList();

            for (int i = 0; i < group.CharacterGuids.Count; i++)
            {
                var guid = group.CharacterGuids[i];
                var character = allChars.FirstOrDefault(c => c.Guid == guid);
                if (character == null) continue;

                int capturedIndex = i;
                var row = new Grid
                {
                    ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto,Auto"),
                    Margin = new Thickness(0, 1)
                };

                // Position number
                row.Children.Add(new TextBlock
                {
                    Text = $"{i + 1}.",
                    FontSize = FontScaleService.Small,
                    Foreground = GetBrush("EveTextDisabledBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                    MinWidth = 20,
                    [Grid.ColumnProperty] = 0
                });

                // Character name
                row.Children.Add(new TextBlock
                {
                    Text = character.Name,
                    FontSize = FontScaleService.Body,
                    Foreground = GetBrush("EveTextPrimaryBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    [Grid.ColumnProperty] = 1
                });

                // Move up
                var upBtn = new Button
                {
                    Content = "\u25B2",
                    FontSize = FontScaleService.Tiny,
                    Padding = new Thickness(6, 2),
                    CornerRadius = new CornerRadius(4),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    BorderBrush = GetBrush("EveBorderBrush"),
                    IsEnabled = i > 0,
                    Cursor = new Cursor(StandardCursorType.Hand),
                    MinWidth = 0, MinHeight = 0,
                    Margin = new Thickness(4, 0, 2, 0),
                    [Grid.ColumnProperty] = 2
                };
                upBtn.Click += (_, _) => MoveMemberInGroup(group, capturedIndex, -1);
                row.Children.Add(upBtn);

                // Move down
                var downBtn = new Button
                {
                    Content = "\u25BC",
                    FontSize = FontScaleService.Tiny,
                    Padding = new Thickness(6, 2),
                    CornerRadius = new CornerRadius(4),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    BorderBrush = GetBrush("EveBorderBrush"),
                    IsEnabled = i < group.CharacterGuids.Count - 1,
                    Cursor = new Cursor(StandardCursorType.Hand),
                    MinWidth = 0, MinHeight = 0,
                    [Grid.ColumnProperty] = 3
                };
                downBtn.Click += (_, _) => MoveMemberInGroup(group, capturedIndex, +1);
                row.Children.Add(downBtn);

                ReorderMembersList.Children.Add(row);
            }

            if (group.CharacterGuids.Count == 0)
            {
                ReorderMembersList.Children.Add(new TextBlock
                {
                    Text = "No members — assign characters above.",
                    FontSize = FontScaleService.Small,
                    Foreground = GetBrush("EveTextDisabledBrush")
                });
            }
        }

        private void MoveMemberInGroup(CharacterGroupSettings group, int index, int direction)
        {
            try
            {
                int newIndex = index + direction;
                if (newIndex < 0 || newIndex >= group.CharacterGuids.Count) return;

                (group.CharacterGuids[index], group.CharacterGuids[newIndex]) =
                    (group.CharacterGuids[newIndex], group.CharacterGuids[index]);

                Settings.Save();
                NotifyGroupsChanged();
                BuildReorderPanel();
            }
            catch (Exception ex) { Debug.WriteLine($"Error moving member: {ex}"); }
        }

        private void OnMoveGroupLeft(object? sender, RoutedEventArgs e)
        {
            try
            {
                if (_expandedGroup == null) return;
                var groups = Settings.CharacterGroups;
                int index = groups.IndexOf(_expandedGroup);
                if (index <= 0) return;

                (groups[index - 1], groups[index]) = (groups[index], groups[index - 1]);
                Settings.Save();
                NotifyGroupsChanged();
                BuildGroupChips();
            }
            catch (Exception ex) { Debug.WriteLine($"Error moving group: {ex}"); }
        }

        private void OnMoveGroupRight(object? sender, RoutedEventArgs e)
        {
            try
            {
                if (_expandedGroup == null) return;
                var groups = Settings.CharacterGroups;
                int index = groups.IndexOf(_expandedGroup);
                if (index < 0 || index >= groups.Count - 1) return;

                (groups[index], groups[index + 1]) = (groups[index + 1], groups[index]);
                Settings.Save();
                NotifyGroupsChanged();
                BuildGroupChips();
            }
            catch (Exception ex) { Debug.WriteLine($"Error moving group: {ex}"); }
        }

        #endregion

        #region Group Lifecycle

        private async void OnNewGroupClick(object? sender, RoutedEventArgs e)
        {
            try { await CreateNewGroup(); }
            catch (Exception ex) { Debug.WriteLine($"Error creating group: {ex}"); }
        }

        private async System.Threading.Tasks.Task CreateNewGroup()
        {
            string? name = await ShowNameInputDialog("New Group",
                "Group " + (Settings.CharacterGroups.Count + 1));
            if (string.IsNullOrWhiteSpace(name)) return;

            var group = new CharacterGroupSettings { Name = name };
            Settings.CharacterGroups.Add(group);
            Settings.Save();
            RebuildUI();
        }

        #endregion

        private void OnCloseClick(object? sender, RoutedEventArgs e)
        {
            AppServices.EventAggregator?.Publish(EveLens.Common.Events.SettingsChangedEvent.Instance);
            Close();
        }

        private static void NotifyGroupsChanged()
        {
            AppServices.EventAggregator?.Publish(EveLens.Common.Events.SettingsChangedEvent.Instance);
        }

        private IBrush? GetBrush(string key)
        {
            if (this.TryFindResource(key, this.ActualThemeVariant, out var resource) && resource is IBrush brush)
                return brush;
            return null;
        }

        private async System.Threading.Tasks.Task<string?> ShowNameInputDialog(string title, string defaultName)
        {
            string? result = null;
            var nameBox = new TextBox
            {
                Text = defaultName,
                FontSize = FontScaleService.Subheading,
                Margin = new Thickness(0, 8, 0, 0),
                Watermark = "Enter name..."
            };

            var okBtn = new Button
            {
                Content = "OK",
                FontSize = FontScaleService.Body,
                Padding = new Thickness(12, 5),
                CornerRadius = new CornerRadius(12),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var dialog = new Window
            {
                Title = title,
                Width = 320, Height = 160,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new StackPanel
                {
                    Margin = new Thickness(16),
                    Children =
                    {
                        new TextBlock { Text = "Name:", FontSize = FontScaleService.Subheading },
                        nameBox,
                        okBtn
                    }
                }
            };

            nameBox.AttachedToVisualTree += (_, _) => { nameBox.Focus(); nameBox.SelectAll(); };
            okBtn.Click += (_, _) =>
            {
                result = nameBox.Text?.Trim();
                if (!string.IsNullOrEmpty(result))
                    dialog.Close();
            };

            await dialog.ShowDialog(this);
            return result;
        }

        private sealed record GroupCharacterPair(CharacterGroupSettings Group, Character Character);
    }
}
