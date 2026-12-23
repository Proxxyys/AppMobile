using front.Models;
using Microsoft.Maui.Platform;
using System.Text.Json;

namespace front.Views;

public partial class ClinicPickerPage : ContentPage
{
    private readonly DatabaseService _db;

    private List<Clinic> _clinics = new();
    private Clinic? _selectedClinic;

    private readonly TaskCompletionSource<Clinic?> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ClinicPickerPage(DatabaseService db)
    {
        InitializeComponent();

        _db = db;
        MapWebView.Navigating += OnWebViewNavigating;

    }

    public Task<Clinic?> PickAsync() => _tcs.Task;
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_clinics.Count > 0)
            return;

        try { _clinics = await _db.GetClinicsAsync(); }
        catch (Exception)
        {
            await DisplayAlertAsync("Ошибка", "Не удалось загрузить поликлиники.", "ОК");
            return;
        }

        if (_clinics.Count == 0)
        {
            MapWebView.IsVisible = false;
            NoClinicsLabel.IsVisible = true;
            return;
        }

        MapWebView.Navigated -= OnMapNavigated;
        MapWebView.Navigated += OnMapNavigated;
        LoadMap();
        _ = CheckMapTimeoutAsync();
    }

    private void LoadMap()
    {
        var clinicsJson = JsonSerializer.Serialize(_clinics, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        var html = $@"
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset='utf-8' />
                <meta name='viewport' content='width=device-width, initial-scale=1.0'>
                <link rel='stylesheet' href='https://unpkg.com/leaflet@1.7.1/dist/leaflet.css' />
                <style>
                    html, body, #map {{ height: 100%; margin: 0; padding: 0; }}
                </style>
            </head>
            <body>
                <div id='map'></div>
                <script>window.onerror = function() {{ window.location.href = 'clinic://map-error'; }};</script>
                <script src='https://unpkg.com/leaflet@1.7.1/dist/leaflet.js' onerror=""window.location.href='clinic://map-error'""></script>
                <script>
                    var map = L.map('map').setView([45.0355, 38.9753], 12);

                    L.tileLayer('https://{{s}}.tile.opentopomap.org/{{z}}/{{x}}/{{y}}.png', {{
                        attribution: '© OpenStreetMap contributors, SRTM | © OpenTopoMap',
                        maxNativeZoom: 17,
                        maxZoom: 19
                    }}).addTo(map);

                    map.on('load', function() {{ window.location.href = 'clinic://map-ready'; }});
                    window.location.href = 'clinic://map-ready';
                    var clinics = {clinicsJson};

                    clinics.forEach(function(c) {{
                        var marker = L.marker([c.latitude, c.longitude]).addTo(map);
                        var label = document.createElement('span');
                        label.textContent = c.name + ' - ' + c.address;
                        marker.bindPopup(label);
                        marker.on('click', function() {{
                            window.location.href = 'clinic://select?id=' + c.id;
                        }});
                    }});
                </script>
            </body>
            </html>";

        MapWebView.Source = new HtmlWebViewSource { Html = html };
    }

    private void OnWebViewNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme == "clinic" && uri.Host == "map-ready")
        {
            e.Cancel = true;
            _mapReady = true;
            return;
        }
        if (uri.Scheme == "clinic" && uri.Host == "map-error")
        {
            e.Cancel = true;
            _ = ShowListFallbackAsync();
            return;
        }
        if (uri.Scheme != "clinic" || uri.Host != "select") return;

        e.Cancel = true;

        var queryStart = e.Url.IndexOf('?');
        if (queryStart < 0) return;

        var query = e.Url.Substring(queryStart + 1);
        foreach (var pair in query.Split('&'))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2 && kv[0] == "id" && int.TryParse(kv[1], out var id))
            {
                var clinic = _clinics.FirstOrDefault(c => c.Id == id);
                if (clinic != null)
                {
                    _selectedClinic = clinic;
                    SelectedClinicLabel.Text = clinic.Name;
                    SelectedAddressLabel.Text = clinic.Address;
                    SelectionFrame.IsVisible = true;
                    ConfirmButton.IsEnabled = true;
                }
                break;
            }
        }
    }

    private bool _mapReady;
    private bool _fallbackOpen;
    private async Task CheckMapTimeoutAsync()
    {
        await Task.Delay(15000);
        if (!_mapReady && !_tcs.Task.IsCompleted) await ShowListFallbackAsync();
    }

    private async void OnMapNavigated(object? sender, WebNavigatedEventArgs e)
    {
        if (e.Result != WebNavigationResult.Success) await ShowListFallbackAsync();
    }

    private async Task ShowListFallbackAsync()
    {
        if (_fallbackOpen || _tcs.Task.IsCompleted || _clinics.Count == 0) return;
        _fallbackOpen = true;
        try
        {
            var choices = _clinics.Select(c => $"{c.Id}. {c.Name} — {c.Address}").ToArray();
            var chosen = await DisplayActionSheetAsync("Выбор поликлиники списком", "Отмена", null, choices);
            var index = Array.IndexOf(choices, chosen);
            if (index < 0) return;
            _selectedClinic = _clinics[index];
            SelectedClinicLabel.Text = _selectedClinic.Name;
            SelectedAddressLabel.Text = _selectedClinic.Address;
            SelectionFrame.IsVisible = true;
            ConfirmButton.IsEnabled = true;
        }
        finally { _fallbackOpen = false; }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _tcs.TrySetResult(null);
        MapWebView.Navigating -= OnWebViewNavigating;
        MapWebView.Navigated -= OnMapNavigated;
    }

    private async void OnConfirmClicked(object sender, EventArgs e)
    {
        _tcs.TrySetResult(_selectedClinic);
        await Navigation.PopAsync();
    }

    private async void OnCancelClicked(object sender, EventArgs e)
    {
        _tcs.TrySetResult(null);
        await Navigation.PopAsync();
    }
}