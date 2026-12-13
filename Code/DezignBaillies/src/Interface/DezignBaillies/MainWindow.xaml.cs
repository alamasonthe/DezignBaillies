using System.IO;
using System.Text.Json;
using System.Windows;
using DezignBaillies.Contracts.Interfaces;
using DezignBaillies.DialogHost;
using DezignBaillies.DialogHost.Pages.Settings;
using Theming.Services;

namespace DezignBaillies
{
    public partial class MainWindow : Window
    {
        private ISettingsService _settingsService;

        public MainWindow(ISettingsService settingsService)
        {
            _settingsService = settingsService;
            InitializeComponent();
            ThemeService.ThemeChanged += UpdateThemeButton;
            Closed += (_, _) => ThemeService.ThemeChanged -= UpdateThemeButton;
        }

        internal void SetModalBackground(bool visible)
        {
            ModalBackground.SetVisible(MainContent, ModalOverlay, visible);
        }

        internal async Task LoadThemeAsync()
        {
            string? theme = null;
            try
            {
                theme = await _settingsService.GetSetting("Theme");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                // Keep the default theme if the settings file is inaccessible.
            }
            ThemeService.ApplyTheme(theme is "Light" or "HighContrast" ? theme : "Dark");
        }

        private void UpdateThemeButton(string theme)
        {
            ThemeButton.Content = IconService.FluentGlyph(theme switch
            {
                "Light" => "ic_fluent_weather_moon_24_regular",
                "Dark" => "ic_fluent_heart_circle_24_regular",
                _ => "ic_fluent_weather_sunny_24_regular"
            });
        }

        private async void ThemeButton_Click(object sender, RoutedEventArgs e)
        {
            var nextTheme = ThemeService.CurrentTheme switch
            {
                "Light" => "Dark",
                "Dark" => "HighContrast",
                _ => "Light"
            };

            ThemeService.ApplyTheme(nextTheme);
            ThemeButton.IsEnabled = false;
            bool saved;
            try
            {
                saved = await _settingsService.SaveSetting("Theme", nextTheme);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                saved = false;
            }
            finally
            {
                ThemeButton.IsEnabled = true;
            }

            if (!saved && IsVisible)
                DialogService.ShowMessage(this, "Theme", "The theme preference could not be saved.",
                    "ic_fluent_error_circle_24_regular", "App.Danger");
        }

        private void MenuButton_Click(object sender, RoutedEventArgs e)
        {
            MenuButton.ContextMenu.PlacementTarget = MenuButton;
            MenuButton.ContextMenu.IsOpen = true;
        }

        private void SettingsMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var page = new SettingsPage(_settingsService);
            var dialog = new ModalDialog("Settings", page, page.Actions, "ic_fluent_settings_24_regular")
            {
                Owner = this,
                Width = 720,
                Height = 360
            };
            dialog.ShowDialog();
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
