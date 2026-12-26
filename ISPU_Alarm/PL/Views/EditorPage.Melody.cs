using static ISPU_Alarm.AppCore.Interfaces.DTO.EditorState;
using ISPU_Alarm.PL.Services;
using static ISPU_Alarm.PL.ViewModels.EditorViewModel;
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
        SemanticProperties.SetDescription(_playing, "Прослушать");
        _playing = null;
    }

    private ImageButton PlayButton(string? path)
    {
        var play = Icon("action_play.png", "Прослушать", 44);
        play.Clicked += async (_, _) =>
        {
            bool stop = _playing == play;
            StopAudio();
            if (stop) return;
            var audio = _audio = new MelodyAudio();
            audio.Finished += () => Dispatcher.Dispatch(() => { if (_audio == audio) StopAudio(); });
            _playing = play;
            play.Source = "action_stop.png";
            SemanticProperties.SetDescription(play, "Остановить");
            try { await audio.Play(path); }
            catch (Exception e)
            {
                if (_audio != audio) return;
                StopAudio();
                await _page.ShowDialogAsync("Не удалось воспроизвести мелодию", e.Message, "ОК");
            }
        };
        return play;
    }

    private void MelodyPicker()
    {
        var grid = Columns(1, 0, 0, 0, 0);
        var label = Text(_vm.Data.TuneLabel, 16);
        label.Margin = new Thickness(8, 0);
        Add(grid, label, 0, 0);
        Add(grid, Line(2, true), 0, 1);
        var selected = _vm.Data.Rows(Tune).FirstOrDefault(m => m["id"] == _vm.State.Get("melody_id"));
        var play = PlayButton(selected?.Get("path"));
        play.IsEnabled = selected != null || _vm.State.Get("melody_id") == "";
        Add(grid, play, 0, 2);
        Add(grid, Line(2, true), 0, 3);
        var choose = Icon("action_dropdown.png", "Выбрать мелодию", 44, 12);
        var field = Field(grid);
        choose.Clicked += (_, _) => ShowList(field, _vm.Data.Tunes, name =>
            Change("melody_id", _vm.Data.Rows(Tune).FirstOrDefault(m => m["label"] == name)?.Get("id") ?? ""),
            _vm.Data.TuneLabel, literal: true, arrow: choose);
        Add(grid, choose, 0, 4);
        Put(Row(Tune, field, wide: true));
    }

    private bool AudioFormActive => _vm.State.Entity == Tune &&
        (_vm.State.Adding || _vm.State.Changing && _vm.State.Single && _vm.State.Get("id") != "");

    private bool PendingAudio => AudioFormActive && _vm.State.Get("audio/pending") == "1";

    private bool _checkedOldCopies;

    private async void CheckOldCopies()
    {
        if (_busy || !IsVisible || !AudioFormActive || _checkedOldCopies) return;
        _checkedOldCopies = true;
        try
        {
            var references = _vm.Data.ReferencedMelodyPaths();
            var copies = await Task.Run(() => MelodyAudio.UnusedCopies(references));
            if (copies.Count == 0) return;
            if (_busy || !IsVisible || !AudioFormActive || _page.DialogVisible)
            {
                _checkedOldCopies = false;
                return;
            }
            string types = string.Join(", ", copies.Select(f => f.Extension).Distinct(StringComparer.OrdinalIgnoreCase).Take(6));
            double total = copies.Sum(f => (double)f.Length) / (1024 * 1024);
            if (!await _page.ShowDialogAsync("Очистить Melodies?",
                $"Неиспользуемые копии: {copies.Count} ({total:N2} МБ).\nТипы: {types}.\n" +
                "Удалить эти копии из каталога приложения? Исходные файлы останутся на месте.", "Удалить", "Оставить")) return;
            int removed = 0;
            await _page.RunWithProgressAsync("Очистка Melodies", async (token, report) =>
            {
                var keep = _vm.Data.ReferencedMelodyPaths();
                report("Удаление подтверждённых копий...");
                removed = await Task.Run(() => MelodyAudio.CleanCopies(copies, keep, token), token);
            });
            if (removed != copies.Count)
                await _page.ShowDialogAsync("Очистка", $"Удалено: {removed} из {copies.Count}. Остальные файлы изменились, заняты или используются.", "ОК");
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
        bool many = _vm.State.Mode == Generate;
        if (!many) Write("Название", "название мелодии");
        var files = _vm.State.Items("files");
        string saved = _vm.State.Get("path");
        string directory = saved == "" ? "" : Path.GetDirectoryName(MelodyAudio.Resolve(saved)) ?? "";
        string original = files.Length == 1 ? _vm.State.Get("file/" + files[0]) : _vm.State.Get("file_name");
        var path = AudioEntry("directory", @"напр., ...\MyData\MyMusic", directory);
        var file = AudioEntry("file", "напр., MyMelody.mp3", original);
        if (many)
        {
            var folder = Icon("action_add_directory.png", "Выбрать папку", 36, 7);
            folder.Clicked += async (_, _) => await ImportAudioAsync(true);
            Put(Row("Путь", Field(TextFieldGrid(path, folder)), wide: true));
        }
        else
        {
            path.IsReadOnly = true;
            Put(Row("Путь", Field(path), wide: true));
        }
        var picker = Icon("action_add_file.png", many ? "Выбрать файлы" : "Выбрать файл", 36, 7);
        picker.Clicked += async (_, _) => await ImportAudioAsync(false);
        Put(Row("Файл", Field(TextFieldGrid(file, picker)), wide: true));

        string initialDirectory = _vm.State.Get("audio/readyDirectory", directory);
        string initialFile = _vm.State.Get("audio/readyFile", original);
        void Edited(object? sender, TextChangedEventArgs args)
        {
            string name = MelodyAudio.Normalize(file.Text ?? "");
            string location = MelodyAudio.Normalize(path.Text ?? "");
            if (!many && Path.IsPathFullyQualified(name))
            {
                location = Path.GetDirectoryName(name) ?? "";
                path.Text = location;
            }
            _vm.State.Set("audio/directory", location);
            _vm.State.Set("audio/file", name);
            bool changed = name != initialFile || location != initialDirectory;
            bool empty = name == "" && (many ? location == "" : initialFile == "");
            _vm.State.Set("audio/pending", changed && !empty ? "1" : "");
            RefreshPreview();
        }
        if (many) path.TextChanged += Edited;
        file.TextChanged += Edited;
        foreach (var id in files)
        {
            var row = Columns(1, 0, 0);
            Add(row, Text(_vm.State.Get("file/" + id), 16), 0, 0);
            Add(row, PlayButton(id), 0, 1);
            var remove = Icon("action_delete.png", "Убрать файл", 44, 10);
            remove.Clicked += (_, _) =>
            {
                StopAudio();
                MelodyAudio.Remove(id);
                if (!PendingAudio && _vm.State.Get("audio/last") == id)
                {
                    _vm.State.Set("audio/file", _vm.State.Get("file_name"));
                    _vm.State.Set("audio/directory", directory);
                    _vm.State.Set("audio/readyFile", _vm.State.Get("file_name"));
                    _vm.State.Set("audio/readyDirectory", directory);
                    _vm.State.Set("audio/last", "");
                }
                Change("files", string.Join("|", files.Where(f => f != id)));
            };
            Add(row, remove, 0, 2);
            Put(Field(row));
        }
    }

    private Entry AudioEntry(string key, string hint, string fallback)
    {
        var input = Input(hint, 17);
        input.Text = _vm.State.Get("audio/" + key, fallback);
        input.IsSpellCheckEnabled = false;
        input.IsTextPredictionEnabled = false;
        input.ReturnType = ReturnType.Done;
        input.Unfocused += (_, _) =>
        {
            string normalized = MelodyAudio.Normalize(input.Text ?? "");
            if (AudioFormActive && input.Text != normalized && _vm.State.Get("audio/" + key) == normalized)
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
        bool many = _vm.State.Mode == Generate;
        var accepted = new List<(string Id, AudioSource Source)>();
        bool kept = false;
        try
        {
            bool directoryOnly = folder == true || folder == null && _vm.State.Get("audio/file") == "";
            AudioSelection? selection = null;
            await _page.RunWithProgressAsync("Выбор мелодий", async (token, report) =>
            {
                report(directoryOnly ? "Проверка списка файлов в папке..." : "Получение списка файлов...");
                selection = folder switch
                {
                    true => await MelodyAudio.Folder(token),
                    false => await MelodyAudio.Pick(many, token),
                    null => await MelodyAudio.FromText(_vm.State.Get("audio/directory"), _vm.State.Get("audio/file"), many, token)
                };
            });
            if (selection == null) return;
            var files = selection.Files;
            if (files.Count == 0)
            {
                await _page.ShowDialogAsync("Импорт", $"Нет доступных файлов с аудиорасширением. Пропущено: {selection.Skipped}.", "ОК");
                return;
            }
            if ((directoryOnly || files.Count > 1) && !await _page.ShowDialogAsync(
                directoryOnly ? "Загрузить мелодии из папки?" : "Загрузить выбранные мелодии?",
                selection.Summary + "\nПроверить воспроизведение и подготовить копии?", "Продолжить", "Отмена")) return;

            await _page.RunWithProgressAsync("Проверка мелодий", async (token, report) =>
            {
                for (int i = 0; i < files.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var file = files[i];
                    string name = file.Name.Length > 64 ? file.Name[..60] + "..." : file.Name;
                    report($"{i + 1} из {files.Count}\n{name}");
                    try { accepted.Add((await MelodyAudio.Import(file, token), file)); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception e) when (many && e is not OutOfMemoryException) { }
                }
            });
            if (accepted.Count > 0)
            {
                if (!many) DiscardFiles();
                var ids = many ? _vm.State.Items("files").ToList() : new List<string>();
                foreach (var (id, source) in accepted)
                {
                    string title = Path.GetFileNameWithoutExtension(source.Name);
                    ids.Add(id);
                    _vm.State.Set("file/" + id, source.Name);
                    _vm.State.Set("title/" + id, title);
                    if (!many && _vm.State.Get("Название").Length == 0) _vm.State.Set("Название", title);
                }
                var last = accepted[^1];
                string location = MelodyAudio.Normalize(last.Source.DirectoryName);
                string name = !directoryOnly && accepted.Count == 1 ? last.Source.Name : "";
                _vm.State.Set("audio/directory", location);
                _vm.State.Set("audio/file", name);
                _vm.State.Set("audio/readyDirectory", location);
                _vm.State.Set("audio/readyFile", name);
                _vm.State.Set("audio/last", last.Id);
                _vm.State.Set("audio/pending", "");
                _vm.State.Set("files", string.Join("|", ids));
                kept = true;
                SaveDraft();
                Render();
            }
            if (files.Count > accepted.Count)
                await _page.ShowDialogAsync("Импорт", $"Подготовлено: {accepted.Count}. Отклонено при проверке: {files.Count - accepted.Count}. Пропущено при отборе: {selection.Skipped}.", "ОК");
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e)
        {
            await _page.ShowDialogAsync("Не удалось открыть аудиофайл", e.Message, "ОК");
            return;
        }
        finally
        {
            if (!kept) foreach (var item in accepted) MelodyAudio.Remove(item.Id);
        }
    }
}
