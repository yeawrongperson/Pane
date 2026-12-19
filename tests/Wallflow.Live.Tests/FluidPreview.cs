using System.Drawing;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Forms = System.Windows.Forms;

namespace Wallflow;

// Isolated visual test of the real bundled renderer; never applies wallpapers
// or changes the user's saved settings. Closing the window releases loopback.
internal static class FluidPreview
{
    [STAThread]
    public static void Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Forms.Application.EnableVisualStyles();
        using var form = new Forms.Form
        {
            Text = "Pane bass preview - loading", ClientSize = new Size(1100, 790),
            StartPosition = Forms.FormStartPosition.CenterScreen
        };
        CoreWebView2Controller? controller = null;
        LoopbackAudio? audio = null;
        using var timer = new Forms.Timer { Interval = 40 };
        bool sending = false;
        bool ready = false;
        bool closing = false;
        int audioRevision = 0;
        var root = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, "preview-data");
        var toolbar = new Forms.FlowLayoutPanel
        {
            Dock = Forms.DockStyle.Top, Height = 90, Padding = new Forms.Padding(10, 8, 10, 0),
            BackColor = Color.FromArgb(30, 31, 40), ForeColor = Color.White
        };
        var react = new Forms.CheckBox { Text = "React to bass", Checked = true, AutoSize = true, Margin = new(4, 5, 20, 0) };
        var amount = new Forms.TrackBar { Minimum = 0, Maximum = 100, Value = 57, Width = 200, Height = 30, TickStyle = Forms.TickStyle.None };
        var amountLabel = new Forms.Label { Text = "Bass reaction 57%", AutoSize = true, Margin = new(10, 6, 10, 0) };
        var levelLabel = new Forms.Label { Text = "Bass input", AutoSize = true, Margin = new(15, 6, 8, 0) };
        var level = new Forms.ProgressBar { Width = 100, Height = 16, Maximum = 1000, Margin = new(0, 7, 0, 0) };
        toolbar.Controls.AddRange([react, amount, amountLabel, levelLabel, level]);
        toolbar.SetFlowBreak(level, true);
        var outputLabel = new Forms.Label { Text = "Audio output", AutoSize = true, Margin = new(4, 8, 8, 0) };
        var output = new Forms.ComboBox { DropDownStyle = Forms.ComboBoxStyle.DropDownList, Width = 390, Margin = new(0, 4, 10, 0), AccessibleName = "Audio output" };
        foreach (var device in LoopbackAudio.ListOutputs()) output.Items.Add(device);
        output.SelectedIndex = 0;
        var outputPreference = Path.Combine(root, "audio-output.json");
        try
        {
            if (File.Exists(outputPreference))
            {
                var savedOutput = JsonSerializer.Deserialize<string?>(File.ReadAllText(outputPreference));
                for (int i = 0; i < output.Items.Count; i++)
                    if (((AudioOutput)output.Items[i]!).Id == savedOutput) { output.SelectedIndex = i; break; }
            }
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { }
        var audioStatus = new Forms.Label { Text = "Waiting for audio", Width = 490, AutoEllipsis = true, Margin = new(5, 8, 0, 0) };
        toolbar.Controls.AddRange([outputLabel, output, audioStatus]);
        form.Controls.Add(toolbar);
        Rectangle ViewBounds() => new(0, 90, Math.Max(1, form.ClientSize.Width), Math.Max(1, form.ClientSize.Height - 90));
        async Task SendOptionAsync(string key, object value)
        {
            if (!ready || closing || controller is null) return;
            try { await controller.CoreWebView2.ExecuteScriptAsync($"livelyPropertyListener({JsonSerializer.Serialize(key)},{JsonSerializer.Serialize(value)})"); }
            catch (Exception error) { if (!closing) form.Text = "Pane bass preview - " + error.Message; }
        }
        react.CheckedChanged += async (_, _) => await SendOptionAsync("bassReact", react.Checked);
        amount.ValueChanged += async (_, _) =>
        {
            amountLabel.Text = $"Bass reaction {amount.Value}%";
            await SendOptionAsync("audioFlow", amount.Value);
        };
        async Task RestartAudioAsync()
        {
            if (!ready || closing || output.SelectedItem is not AudioOutput selected) return;
            var revision = ++audioRevision;
            audio?.Stop();
            audio = new LoopbackAudio(selected.Id);
            Directory.CreateDirectory(root);
            File.WriteAllText(outputPreference, JsonSerializer.Serialize(selected.Id));
            level.Value = 0;
            audioStatus.Text = "Listening — waiting for sound";
            form.Text = "Pane bass preview - " + selected.Name;
            await SendOptionAsync("bassReact", false);
            if (revision == audioRevision && !closing) await SendOptionAsync("bassReact", react.Checked);
            timer.Start();
        }
        output.SelectedIndexChanged += async (_, _) => await RestartAudioAsync();
        form.Shown += async (_, _) =>
        {
            try
            {
                var catalog = new LiveWallpaperCatalog(root);
                var preset = LiveWallpaperCatalog.Presets.Single(p => p.Id == "fluids");
                var folder = catalog.PathFor(preset);
                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(root, "webview"));
                controller = await environment.CreateCoreWebView2ControllerAsync(form.Handle);
                controller.Bounds = ViewBounds();
                controller.CoreWebView2.SetVirtualHostNameToFolderMapping("preview.pane.invalid", folder, CoreWebView2HostResourceAccessKind.DenyCors);
                controller.CoreWebView2.NavigationCompleted += async (_, args) =>
                {
                    try
                    {
                        if (closing) return;
                        if (!args.IsSuccess) { form.Text = "Pane bass preview - navigation failed"; return; }
                        ready = false;
                        timer.Stop();
                        audio?.Stop();
                        foreach (var control in catalog.GetControls(preset))
                            await controller.CoreWebView2.ExecuteScriptAsync($"livelyPropertyListener({JsonSerializer.Serialize(control.Key)},{control.Value.GetRawText()})");
                        ready = true;
                        await SendOptionAsync("bassReact", react.Checked);
                        await SendOptionAsync("audioFlow", amount.Value);
                        if (closing) return;
                        await RestartAudioAsync();
                    }
                    catch (Exception error)
                    {
                        if (closing) return;
                        File.WriteAllText(Path.Combine(root, "error.txt"), error.ToString());
                        form.Text = "Pane bass preview - failed (see preview-data/error.txt)";
                    }
                };
                controller.CoreWebView2.Navigate("https://preview.pane.invalid/index.html");
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, "error.txt"), error.ToString());
                form.Text = "Pane bass preview - failed (see preview-data/error.txt)";
            }
        };
        timer.Tick += async (_, _) =>
        {
            if (closing || !ready || sending || controller is null) return;
            if (audio?.Spectrum is not { } spectrum)
            {
                level.Value = 0;
                audioStatus.Text = audio?.Error ?? "No audio on selected output";
                return;
            }
            sending = true;
            try
            {
                using var bands = JsonDocument.Parse(spectrum);
                var samples = bands.RootElement.EnumerateArray().Skip(2).Take(8).Select(v => v.GetDouble()).ToArray();
                var rms = Math.Sqrt(samples.Select(v => v * v).DefaultIfEmpty().Average());
                level.Value = Math.Clamp((int)(rms / (rms + 0.035) * 1000), 0, 1000);
                audioStatus.Text = rms > 0.001 ? "Receiving bass" : "Receiving audio — little bass";
                var response = await controller.CoreWebView2.ExecuteScriptAsync($"livelyAudioListener({spectrum}); JSON.stringify({{push:bassMotion.push,swell:bassMotion.swell,speed:bassMotion.speed}})");
                if (JsonSerializer.Deserialize<string>(response) is { } responseJson)
                {
                    using var motion = JsonDocument.Parse(responseJson);
                    var push = motion.RootElement.GetProperty("push").GetDouble();
                    var swell = motion.RootElement.GetProperty("swell").GetDouble();
                    var speed = motion.RootElement.GetProperty("speed").GetDouble();
                    audioStatus.Text = $"Flow {speed:F2}× — kick {push:P0}, bass {swell:P0}";
                }
            }
            catch (Exception error)
            {
                if (!closing) audioStatus.Text = "Preview audio error: " + error.Message;
            }
            finally { sending = false; }
        };
        form.Resize += (_, _) => { if (controller is not null) controller.Bounds = ViewBounds(); };
        form.FormClosing += (_, _) => { closing = true; ready = false; timer.Stop(); audio?.Stop(); };
        form.FormClosed += (_, _) => controller?.Close();
        Forms.Application.Run(form);
    }
}
