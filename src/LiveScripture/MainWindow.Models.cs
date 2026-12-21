using System.IO;
using System.Windows;
using LiveScripture.Core;
using LiveScripture.Speech;

namespace LiveScripture;

/// <summary>Settings › Speech model: "Get the most accurate listening file". The only moment the app uses the internet.</summary>
public partial class MainWindow
{
    CancellationTokenSource? _getModel;

    const string AboutMostAccurate = "A larger listening file that catches more words correctly. It is one 2.2 GB download; after that it works offline like the rest of the app.";
    const string AboutMostAccurateWeak = "A larger listening file that catches more words correctly (2.2 GB). This computer has no separate graphics card, so it would be too slow here to keep up with a sermon: the one you have is the better choice.";

    /// <summary>Shows the offer only while the most accurate model is not on this computer yet.</summary>
    void RefreshGetModel(string? message = null)
    {
        bool have = SpeechModel.HasMostAccurate(ModelBox.Items.Cast<object>());
        GetModelPanel.Visibility = have && _getModel == null && message == null ? Visibility.Collapsed : Visibility.Visible;
        GetModelButton.Visibility = have || _getModel != null ? Visibility.Collapsed : Visibility.Visible;
        GetModelText.Text = message ?? (Graphics.IsStrong ? AboutMostAccurate : AboutMostAccurateWeak);
        bool started = File.Exists(Path.Combine(ModelDownload.Folder, ModelDownload.MostAccurate.FileName + ".part"));
        GetModelButtonText.Text = started ? "Finish getting the most accurate listening file" : "Get the most accurate listening file";
    }

    void GetModel_Click(object sender, RoutedEventArgs e) => _ = GetModelAsync(ModelDownload.MostAccurate, ModelDownload.Folder);

    void GetModelStop_Click(object sender, RoutedEventArgs e) => _getModel?.Cancel();

    /// <summary>Downloads a model, then puts it in the Speech model list (and chooses it on a computer that can run it).</summary>
    async Task<bool> GetModelAsync(ModelFile file, string folder)
    {
        if (_getModel != null) return false;
        _getModel = new CancellationTokenSource();
        var token = _getModel.Token;
        GetModelButton.Visibility = Visibility.Collapsed;
        GetModelProgress.Visibility = Visibility.Visible;
        GetModelBar.Value = 0;
        GetModelStatus.Text = "Connecting…";
        var progress = new Progress<DownloadProgress>(p =>
        {
            GetModelBar.Value = p.Total > 0 ? (double)p.Done / p.Total : 0;
            GetModelStatus.Text = p.Checking ? "Checking the file…" : $"Downloading… {ModelDownload.Gb(p.Done)} of {ModelDownload.Gb(p.Total)}";
        });
        string? message;
        bool ok = false;
        try
        {
            var path = await Task.Run(() => ModelDownload.GetAsync(file, folder, progress, token), token);
            var m = SpeechModel.Describe(path, chosen: false)!;
            int at = 0;
            while (at < ModelBox.Items.Count && ModelBox.Items[at] is SpeechModel o && o.Rank <= m.Rank) at++;
            if (ModelBox.Items.Count == 1 && ModelBox.Items[0] is string) ModelBox.Items.Clear();
            ModelBox.Items.Insert(Math.Min(at, ModelBox.Items.Count), m);
            if (Graphics.IsStrong || ModelBox.SelectedItem is not SpeechModel) ModelBox.SelectedItem = m;
            message = Graphics.IsStrong
                ? "Done. The most accurate listening file is chosen above and works offline from now on."
                : "Done. It is in the list above as \"" + m.Label + "\"; choose it there if you want to try it.";
            if (_listening) message += " It will be used the next time you press Start listening.";
            ok = true;
        }
        catch (OperationCanceledException) { message = "Stopped. Press the button again to carry on from where it stopped."; }
        catch (DownloadProblem ex) { App.Log(ex); message = ex.Message; }
        catch (Exception ex) { App.Log(ex); message = "The download did not work: " + ex.Message; }
        finally
        {
            _getModel.Dispose(); _getModel = null;
            GetModelProgress.Visibility = Visibility.Collapsed;
        }
        RefreshGetModel(message);
        return ok;
    }
}
