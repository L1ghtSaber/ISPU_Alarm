using ISPU_Alarm.PL.Helpers;
using Key = ISPU_Alarm.AppCore.Interfaces.DTO.EditorFieldKeys;
using Col = ISPU_Alarm.AppCore.Interfaces.DTO.EditorRowKeys;
using Ui = ISPU_Alarm.Resources.Strings.Editor;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.Resources.Strings;
using ISPU_Alarm.PL.Services;
using static ISPU_Alarm.PL.Controls.EditorFields;
using static ISPU_Alarm.PL.Helpers.DrawableElement;

namespace ISPU_Alarm.PL.Views;

public partial class EditorPage
{
    private MelodyAudio? _audio;
    private ImageButton? _playing;

    private void StopAudio()
    {
        var audio = _audio;
        _audio = null;
        audio?.Dispose();
        if (_playing == null) return;
        _playing.Source = "action_play.png";
        SemanticProperties.SetDescription(_playing, Common.Listen);
        _playing = null;
    }

    private ImageButton PlayButton(string? path, string? listen = null)
    {
        var play = Icon("action_play.png", listen ?? Common.Listen, 44);
        play.Clicked += async (_, _) =>
        {
            bool stop = _playing == play;
            StopAudio();
            if (stop) return;
            var audio = _audio = new MelodyAudio();
            audio.Finished += () => Dispatcher.Dispatch(() => { if (_audio == audio) StopAudio(); });
            _playing = play;
            play.Source = "action_stop.png";
            SemanticProperties.SetDescription(play, Common.Stop);
            try { await audio.Play(path); }
            catch (Exception e)
            {
                if (_audio != audio) return;
                StopAudio();
                await _page.ShowDialogAsync(UiMessages.PlaybackFailed, ErrorMessages.Describe(e), Common.Ok);
            }
        };
        return play;
    }

    private string TuneLabel(bool summary) => _vm.SelectedTune ??
        (_vm.State.Get(Col.MelodyId) == "" ? (summary ? Ui.StandardSummary : Ui.Standard) :
            (summary ? Ui.DeletedSummary : Ui.DeletedTune));

    private void MelodyPicker()
    {
        var grid = Columns(1, 0, 0, 0, 0);
        var label = Text(TuneLabel(false), 16);
        label.Margin = new Thickness(8, 0);
        Add(grid, label, 0, 0);
        Add(grid, Line(2, true), 0, 1);
        var selected = _vm.Tunes.FirstOrDefault(m => m[Col.Id] == _vm.State.Get(Col.MelodyId));
        var play = PlayButton(selected?.Get(Col.Path));
        play.IsEnabled = selected != null || _vm.State.Get(Col.MelodyId) == "";
        Add(grid, play, 0, 2);
        Add(grid, Line(2, true), 0, 3);
        var choose = Icon("action_dropdown.png", Ui.ChooseTune, 44, 12);
        var field = Field(grid);
        choose.Clicked += (_, _) =>
        {
            var tunes = _vm.Tunes;
            ShowList(field, ["", .. tunes.Select(m => m[Col.Id])], id => Change(Col.MelodyId, id),
                _vm.State.Get(Col.MelodyId), labels: [Ui.Standard, .. tunes.Select(m => m[Col.Label])], arrow: choose);
        };
        Add(grid, choose, 0, 4);
        Put(Row(Ui.FieldTune, field, wide: true));
    }

    private bool AudioFormActive => _vm.State.Entity == EditorEntity.TUNE &&
        (_vm.State.Adding || _vm.State.Changing && _vm.State.Single && _vm.State.Get(Col.Id) != "");

    private bool PendingAudio => AudioFormActive && _vm.State.Get(Key.AudioPending) == "1";

    private bool _checkedOldCopies;

    private async void CheckOldCopies()
    {
        if (_busy || !IsVisible || !AudioFormActive || _checkedOldCopies) return;
        _checkedOldCopies = true;
        try
        {
            var references = _vm.ReferencedMelodyPaths();
            var copies = await Task.Run(() => MelodyAudio.UnusedCopies(references));
            if (copies.Count == 0) return;
            if (_busy || !IsVisible || !AudioFormActive || _page.DialogVisible)
            {
                _checkedOldCopies = false;
                return;
            }
            string types = string.Join(", ", copies.Select(f => f.Extension).Distinct(StringComparer.OrdinalIgnoreCase).Take(6));
            double total = copies.Sum(f => (double)f.Length) / (1024 * 1024);
            if (!await _page.ShowDialogAsync(UiMessages.CleanupTitle,
                string.Format(UiMessages.ConfirmCleanup, copies.Count, total, types), Common.Delete, Common.Keep)) return;
            int removed = 0;
            await _page.RunWithProgressAsync(UiMessages.CleaningMelodies, async (token, report) =>
            {
                var keep = _vm.ReferencedMelodyPaths();
                report(UiMessages.RemovingCopies);
                removed = await Task.Run(() => MelodyAudio.CleanCopies(copies, keep, token), token);
            });
            if (removed != copies.Count)
                await _page.ShowDialogAsync(UiMessages.Cleanup, string.Format(UiMessages.CleanupResult, removed, copies.Count), Common.Ok);
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            System.Diagnostics.Debug.WriteLine(e);
        }
    }

    private void MelodyForm()
    {
        if (!AudioFormActive) return;
        if (!_checkedOldCopies) Dispatcher.Dispatch(CheckOldCopies);
        bool many = _vm.State.Mode == EditorScope.GENERATE;
        if (!many) Write(Key.Title, Ui.TuneHint);
        var files = _vm.State.Items(Key.Files);
        string saved = _vm.State.Get(Col.Path);
        string directory = saved == "" ? "" : Path.GetDirectoryName(MelodyAudio.Resolve(saved)) ?? "";
        string original = files.Length == 1 ? _vm.State.Get(Key.FilePath + files[0]) : _vm.State.Get(Col.FileName);
        var path = AudioEntry(Col.Directory, Ui.DirectoryExample, directory);
        var file = AudioEntry(Col.File, Ui.FileExample, original);
        if (many)
        {
            var folder = Icon("action_add_directory.png", Common.SelectFolder, 36, 7);
            folder.Clicked += async (_, _) => await ImportAudioAsync(true);
            Put(Row(Ui.FieldPath, Field(TextFieldGrid(path, folder)), wide: true));
        }
        else
        {
            path.IsReadOnly = true;
            Put(Row(Ui.FieldPath, Field(path), wide: true));
        }
        var picker = Icon("action_add_file.png", many ? Common.SelectFiles : Common.SelectFile, 36, 7);
        picker.Clicked += async (_, _) => await ImportAudioAsync(false);
        Put(Row(Ui.FieldFile, Field(TextFieldGrid(file, picker)), wide: true));

        string initialDirectory = _vm.State.Get(Key.AudioReadyDirectory, directory);
        string initialFile = _vm.State.Get(Key.AudioReadyFile, original);
        void Edited(object? sender, TextChangedEventArgs args)
        {
            string name = MelodyAudio.Normalize(file.Text ?? "");
            string location = MelodyAudio.Normalize(path.Text ?? "");
            if (!many && Path.IsPathFullyQualified(name))
            {
                location = Path.GetDirectoryName(name) ?? "";
                path.Text = location;
            }
            _vm.State.Set(Key.AudioDirectory, location);
            _vm.State.Set(Key.AudioFile, name);
            bool changed = name != initialFile || location != initialDirectory;
            bool empty = name == "" && (many ? location == "" : initialFile == "");
            _vm.State.Set(Key.AudioPending, changed && !empty ? "1" : "");
            RefreshPreview();
        }
        if (many) path.TextChanged += Edited;
        file.TextChanged += Edited;
        string listen = Common.Listen, removeFile = Common.RemoveFile;
        foreach (var id in files)
        {
            var row = Columns(1, 0, 0);
            Add(row, Text(_vm.State.Get(Key.FilePath + id), 16), 0, 0);
            Add(row, PlayButton(id, listen), 0, 1);
            var remove = Icon("action_delete.png", removeFile, 44, 10);
            remove.Clicked += (_, _) =>
            {
                StopAudio();
                MelodyAudio.Remove(id);
                if (!PendingAudio && _vm.State.Get(Key.AudioLast) == id)
                {
                    _vm.State.Set(Key.AudioFile, _vm.State.Get(Col.FileName));
                    _vm.State.Set(Key.AudioDirectory, directory);
                    _vm.State.Set(Key.AudioReadyFile, _vm.State.Get(Col.FileName));
                    _vm.State.Set(Key.AudioReadyDirectory, directory);
                    _vm.State.Set(Key.AudioLast, "");
                }
                Change(Key.Files, string.Join("|", files.Where(f => f != id)));
            };
            Add(row, remove, 0, 2);
            Put(Field(row));
        }
    }

    private Entry AudioEntry(string key, string hint, string fallback)
    {
        var input = Input(hint, 17);
        input.Text = _vm.State.Get(Key.AudioPrefix + key, fallback);
        input.IsSpellCheckEnabled = false;
        input.IsTextPredictionEnabled = false;
        input.ReturnType = ReturnType.Done;
        input.Unfocused += (_, _) =>
        {
            string normalized = MelodyAudio.Normalize(input.Text ?? "");
            if (AudioFormActive && input.Text != normalized && _vm.State.Get(Key.AudioPrefix + key) == normalized)
                input.Text = normalized;
        };
        SemanticProperties.SetHint(input, hint);
        input.Completed += async (_, _) =>
        {
            if (PendingAudio) await ImportAudioAsync(null);
        };
        return input;
    }

    private async Task ImportAudioAsync(bool? folder)
    {
        if (_busy || !AudioFormActive) return;
        _busy = true;
        try { await PrepareAudioAsync(folder); }
        finally { _busy = false; }
    }

    private async Task PrepareAudioAsync(bool? folder)
    {
        StopAudio();
        bool many = _vm.State.Mode == EditorScope.GENERATE;
        var accepted = new List<(string Id, AudioSource Source)>();
        bool kept = false;
        try
        {
            bool directoryOnly = folder == true || folder == null && _vm.State.Get(Key.AudioFile) == "";
            AudioSelection? selection = null;
            await _page.RunWithProgressAsync(UiMessages.SelectingMelodies, async (token, report) =>
            {
                report(directoryOnly ? UiMessages.CheckingFolder : UiMessages.GettingFiles);
                selection = folder switch
                {
                    true => await MelodyAudio.Folder(token),
                    false => await MelodyAudio.Pick(many, token),
                    null => await MelodyAudio.FromText(_vm.State.Get(Key.AudioDirectory), _vm.State.Get(Key.AudioFile), many, token)
                };
            });
            if (selection == null) return;
            var files = selection.Files;
            if (files.Count == 0)
            {
                await _page.ShowDialogAsync(UiMessages.Import, string.Format(UiMessages.NoAudioFiles, selection.Skipped), Common.Ok);
                return;
            }
            if ((directoryOnly || files.Count > 1) && !await _page.ShowDialogAsync(
                directoryOnly ? UiMessages.ImportFolder : UiMessages.ImportSelected,
                string.Format(UiMessages.ConfirmAudioImport, selection.Summary), Common.Continue, Common.Cancel)) return;

            await _page.RunWithProgressAsync(UiMessages.CheckingMelodies, async (token, report) =>
            {
                for (int i = 0; i < files.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var file = files[i];
                    string name = file.Name.Length > 64 ? file.Name[..60] + "..." : file.Name;
                    report(string.Format(UiMessages.AudioProgress, i + 1, files.Count, name));
                    try { accepted.Add((await MelodyAudio.Import(file, token), file)); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception e) when (many && e is not OutOfMemoryException) { }
                }
            });
            if (accepted.Count > 0)
            {
                if (!many) DiscardFiles();
                var ids = many ? _vm.State.Items(Key.Files).ToList() : new List<string>();
                foreach (var (id, source) in accepted)
                {
                    string title = Path.GetFileNameWithoutExtension(source.Name);
                    ids.Add(id);
                    _vm.State.Set(Key.FilePath + id, source.Name);
                    _vm.State.Set(Key.FileTitle + id, title);
                    if (!many && _vm.State.Get(Key.Title).Length == 0) _vm.State.Set(Key.Title, title);
                }
                var last = accepted[^1];
                string location = MelodyAudio.Normalize(last.Source.DirectoryName);
                string name = !directoryOnly && accepted.Count == 1 ? last.Source.Name : "";
                _vm.State.Set(Key.AudioDirectory, location);
                _vm.State.Set(Key.AudioFile, name);
                _vm.State.Set(Key.AudioReadyDirectory, location);
                _vm.State.Set(Key.AudioReadyFile, name);
                _vm.State.Set(Key.AudioLast, last.Id);
                _vm.State.Set(Key.AudioPending, "");
                _vm.State.Set(Key.Files, string.Join("|", ids));
                kept = true;
                SaveDraft();
                Render();
            }
            if (files.Count > accepted.Count)
                await _page.ShowDialogAsync(UiMessages.Import, string.Format(UiMessages.AudioResult,
                    accepted.Count, files.Count - accepted.Count, selection.Skipped), Common.Ok);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e)
        {
            await _page.ShowDialogAsync(UiMessages.AudioOpenFailed, ErrorMessages.Describe(e), Common.Ok);
            return;
        }
        finally
        {
            if (!kept) foreach (var item in accepted) MelodyAudio.Remove(item.Id);
        }
    }
}
