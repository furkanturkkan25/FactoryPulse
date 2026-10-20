using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using FactoryPulse.Core.Models;
using FactoryPulse.Desktop.Services;

namespace FactoryPulse.Desktop;

public partial class MainWindow : Window
{
    private readonly DataService _data;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _tick;
    private int _activeAlarmCount;
    private bool _refreshing;

    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#3DDC84"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#F2B544"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#F26D5B"));
    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#EDF4EE"));
    private static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#93A495"));
    private static readonly IBrush Teal = new SolidColorBrush(Color.Parse("#2DD4BF"));

    public MainWindow()
    {
        InitializeComponent();
        _data = new DataService(App.Engine.DatabasePath);
        DbPathText.Text = App.Engine.DatabasePath;

        _timer.Tick += async (_, _) => await RefreshAsync();
        Opened += async (_, _) =>
        {
            await App.Engine.StartAsync();
            _timer.Start();
            await RefreshAsync();
        };
        Closed += (_, _) => _timer.Stop();
    }

    // ---------- Navigation ----------

    private void Nav_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string page })
        {
            return;
        }

        PageOverview.IsVisible = page == "overview";
        PageAlarms.IsVisible = page == "alarms";
        PageReports.IsVisible = page == "reports";
        PageSettings.IsVisible = page == "settings";

        foreach (var (button, key) in new[]
        {
            (NavOverview, "overview"), (NavAlarms, "alarms"), (NavReports, "reports"), (NavSettings, "settings"),
        })
        {
            if (key == page)
            {
                if (!button.Classes.Contains("navActive")) button.Classes.Add("navActive");
            }
            else
            {
                button.Classes.Remove("navActive");
            }
        }

        (PageTitleText.Text, PageSubText.Text) = page switch
        {
            "alarms" => ("Alarmlar", "Sorunları görün ve giderdiğinizi onaylayın."),
            "reports" => ("Raporlar", "Hattın verimliliği ve günlük üretim özeti."),
            "settings" => ("Ayarlar ve Bilgi", "Uygulama nasıl çalışıyor, veriler nerede?"),
            _ => ("Genel Bakış", "Hattın şu anki durumu, saniye saniye güncellenir."),
        };

        _ = RefreshAsync();
    }

    // ---------- Start / Stop ----------

    private async void StartStop_Click(object? sender, RoutedEventArgs e)
    {
        if (App.Engine.IsRunning)
        {
            await App.Engine.StopAsync();
        }
        else
        {
            await App.Engine.StartAsync();
        }

        UpdateStartStopButtons();
        await RefreshAsync();
    }

    private void UpdateStartStopButtons()
    {
        var label = App.Engine.IsRunning ? "⏸  Hattı Durdur" : "▶  Hattı Başlat";
        StartStopButton.Content = label;
        SettingsStartStopButton.Content = label;
        EngineStateText.Text = App.Engine.IsRunning
            ? "Durum: Hat çalışıyor, her saniye ölçüm kaydediliyor."
            : "Durum: Hat durduruldu. Ölçüm alınmıyor.";
    }

    // ---------- Refresh ----------

    private async Task RefreshAsync()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        try
        {
            _tick++;
            ClockText.Text = DateTime.Now.ToString("HH:mm:ss");
            UpdateStartStopButtons();

            var engine = App.Engine;
            if (engine.Latest.TryGetValue("LINE01.MotorStatus", out var motorRaw))
            {
                var motor = (MachineStatus)(int)Math.Round(motorRaw);
                double Get(string tag) => engine.Latest.TryGetValue(tag, out var v) ? v : 0;

                var (statusText, statusBrush, explain) = (engine.IsRunning, motor) switch
                {
                    (false, _) => ("DURDURULDU", Muted, "Hat sizin tarafınızdan durduruldu. Başlat düğmesiyle tekrar çalıştırabilirsiniz."),
                    (_, MachineStatus.Running) => ("ÇALIŞIYOR", Green, "Hat üretimde. Değerler güvenli aralıkta olduğu sürece bu ekran yeşil kalır; sorun çıkarsa üstte kırmızı uyarı görürsünüz."),
                    (_, MachineStatus.Fault) => ("ARIZA VAR", Red, "Hat arıza nedeniyle durdu! Ayrıntı ve onay için soldaki Alarmlar sayfasına bakın."),
                    _ => ("DURDU", Amber, "Hat şu an üretim yapmıyor (bakım/duruş durumu)."),
                };

                HeaderStatusText.Text = statusText;
                HeaderStatusText.Foreground = statusBrush;
                MiniStatusText.Text = $"Hat: {statusText.ToLowerInvariant()} · {ClockText.Text}";
                StatusBigText.Text = motor switch
                {
                    _ when !engine.IsRunning => "Hat durduruldu",
                    MachineStatus.Running => "🟢 Hat çalışıyor",
                    MachineStatus.Fault => "🔴 Hatta arıza var!",
                    _ => "🟡 Hat durdu",
                };
                StatusBigText.Foreground = statusBrush;
                StatusExplainText.Text = explain;

                KpiTemp.Text = $"{Get("LINE01.Temperature"):F1}";
                KpiTemp.Foreground = Get("LINE01.Temperature") > 90 ? Red : Get("LINE01.Temperature") > 80 ? Amber : TextBrush;
                KpiPressure.Text = $"{Get("LINE01.Pressure"):F2}";
                KpiPressure.Foreground = Get("LINE01.Pressure") < 2 ? Red : Get("LINE01.Pressure") < 2.5 || Get("LINE01.Pressure") > 7.5 ? Amber : TextBrush;
                KpiSpeed.Text = $"{Get("LINE01.Speed"):F0}";
                KpiProduced.Text = $"{Get("LINE01.BottleCount"):F0}";
                KpiRejects.Text = $"{Get("LINE01.RejectCount"):F0}";
                KpiRejects.Foreground = Get("LINE01.RejectCount") > 0 ? Amber : TextBrush;
                KpiAlarms.Text = _activeAlarmCount.ToString();
                KpiAlarms.Foreground = _activeAlarmCount > 0 ? Red : Green;
                TrendInfoText.Text = $"Şu an {Get("LINE01.Temperature"):F1} °C · son ölçüm {engine.LastUpdate:HH:mm:ss}";

                if (PageOverview.IsVisible)
                {
                    DrawTrend();
                }
            }
            else if (engine.LastError is not null)
            {
                StatusBigText.Text = "Bir sorun oluştu";
                StatusExplainText.Text = engine.LastError;
            }

            // Alarm + rapor verisi daha seyrek tazelenir (5 sn).
            if (_tick % 5 == 1)
            {
                await RefreshAlarmsAsync();
                if (PageReports.IsVisible)
                {
                    await RefreshReportsAsync();
                }
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void DrawTrend()
    {
        var history = App.Engine.TemperatureHistory;
        TrendCanvas.Children.Clear();
        if (history.Count < 2 || TrendCanvas.Bounds.Width < 50)
        {
            return;
        }

        var width = TrendCanvas.Bounds.Width;
        const double height = 200;
        const double min = 50, max = 102;
        double Y(double v) => height - (Math.Clamp(v, min, max) - min) / (max - min) * (height - 16) - 8;

        // Kritik sınır (90°)
        TrendCanvas.Children.Add(new Line
        {
            StartPoint = new Point(0, Y(90)),
            EndPoint = new Point(width, Y(90)),
            Stroke = Amber,
            StrokeThickness = 1.2,
            StrokeDashArray = [6, 5],
        });

        var points = new Points();
        for (var i = 0; i < history.Count; i++)
        {
            var x = width * i / (history.Count - 1);
            points.Add(new Point(x, Y(history[i])));
        }

        TrendCanvas.Children.Add(new Polyline
        {
            Points = points,
            Stroke = Teal,
            StrokeThickness = 2.4,
            StrokeLineCap = PenLineCap.Round,
        });
    }

    private async Task RefreshAlarmsAsync()
    {
        var alarms = await _data.GetAlarmsAsync();
        _activeAlarmCount = alarms.Count(a => a.IsActive);

        AlarmSummaryText.Text = _activeAlarmCount == 0
            ? "Şu an aktif alarm yok. Her şey yolunda görünüyor 👍"
            : $"{_activeAlarmCount} aktif alarm var — kırmızı kartlar önce ilgilenilmesi gerekenlerdir.";

        AlarmList.Children.Clear();
        if (alarms.Count == 0)
        {
            AlarmList.Children.Add(new TextBlock { Text = "Henüz alarm kaydı yok.", Foreground = Muted });
            return;
        }

        foreach (var alarm in alarms)
        {
            var critical = alarm.Severity == "Critical";
            var state = alarm.IsActive ? "AKTİF" : "çözüldü";
            var ack = alarm.AcknowledgedBy is not null ? $" · onaylayan: {alarm.AcknowledgedBy}" : "";

            var info = new StackPanel { Spacing = 2 };
            info.Children.Add(new TextBlock { Text = alarm.Message, FontWeight = FontWeight.SemiBold, Foreground = TextBrush, FontSize = 14.5, TextWrapping = TextWrapping.Wrap });
            info.Children.Add(new TextBlock
            {
                Text = $"{(critical ? "Kritik" : "Uyarı")} · {alarm.TriggeredAt:HH:mm:ss} · {state}{ack}",
                Foreground = Muted, FontSize = 12,
            });

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(info);

            if (alarm.IsActive && alarm.AcknowledgedBy is null)
            {
                var id = alarm.Id;
                var button = new Button
                {
                    Content = "✓ Onayla",
                    Background = Amber,
                    Foreground = new SolidColorBrush(Color.Parse("#231a04")),
                    FontWeight = FontWeight.Bold,
                    Padding = new Thickness(14, 7),
                    CornerRadius = new CornerRadius(9),
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                };
                button.Click += async (_, _) =>
                {
                    await _data.AcknowledgeAsync(id, "masaüstü");
                    await RefreshAlarmsAsync();
                };
                Grid.SetColumn(button, 1);
                row.Children.Add(button);
            }

            AlarmList.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#171F1A")),
                BorderBrush = new SolidColorBrush(Color.Parse(critical && alarm.IsActive ? "#7a3a32" : "#263329")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(15, 11),
                Opacity = alarm.IsActive ? 1 : 0.62,
                Child = row,
            });
        }
    }

    private async Task RefreshReportsAsync()
    {
        var report = await _data.GetReportAsync();
        if (report is null)
        {
            return;
        }

        OeeValue.Text = $"%{report.Oee * 100:F0}";
        OeeValue.Foreground = report.Oee >= 0.65 ? Green : report.Oee >= 0.4 ? Amber : Red;
        AvaBar.Value = report.Availability * 100;
        PerfBar.Value = report.Performance * 100;
        QualBar.Value = report.Quality * 100;
        AvaText.Text = $"%{report.Availability * 100:F0}";
        PerfText.Text = $"%{report.Performance * 100:F0}";
        QualText.Text = $"%{report.Quality * 100:F1}";
        DailyProduced.Text = report.ProducedToday.ToString();
        DailyRejects.Text = report.RejectsToday.ToString();
        TotalReadings.Text = report.TotalReadings.ToString("N0");
    }
}
