using ISPU_Alarm.Services;
using System.Data;
using System.Text;

namespace ISPU_Alarm;

public partial class MainPage : ContentPage
{
    private readonly DbService _db = new();
    private DataTable? _currentTable;
    private string? _currentTableName;
    private readonly Dictionary<string, Entry> _editors = new();

    public MainPage()
    {
        InitializeComponent();
        TablePicker.ItemsSource = DbService.EditableTables.ToList();
        TablePicker.SelectedIndex = 0;
        UpdateModeUi();
    }
    
    private void OnQ1(object sender, EventArgs e) => Output.Text = _db.Q1_LessonsByTeacher(8);
    private void OnQ2(object sender, EventArgs e) => Output.Text = _db.Q2_TeacherWorkload();

    private void OnQ3(object sender, EventArgs e)
    {
        DataTable t = _db.Q3_FreeClassrooms(day: 5, slot: 2);
        var sb = new StringBuilder($"Свободных аудиторий: {t.Rows.Count}\n");
        foreach (DataRow r in t.Rows)
            sb.AppendLine($"{r[0]} ({r[1]}, мест: {r[2]})");
        Output.Text = sb.ToString();
    }

    private void OnQ4(object sender, EventArgs e)
    {
        DataSet ds = _db.Q4_Directories();
        var sb = new StringBuilder();
        foreach (DataTable t in ds.Tables)
        {
            sb.AppendLine($"-- {t.TableName} ({t.Rows.Count}) --");
            foreach (DataRow r in t.Rows)
                sb.AppendLine($"  {r[0]}  {r[1]}");
        }
        Output.Text = sb.ToString();
    }

    private void OnQ5(object sender, EventArgs e)
        => Output.Text = _db.Q5_MoveLesson(7, 5, 4, 1);
    
    private void UpdateModeUi()
    {
        ModeLabel.Text = "Режим: " + (DbService.ADAPTER_MODE ? "ОТКЛ." : "ПОДКЛ.");
        SaveButton.IsEnabled = DbService.ADAPTER_MODE;
    }

    private void OnTableChanged(object sender, EventArgs e)
    {
        _currentTableName = TablePicker.SelectedItem as string;
        if (_currentTableName is null) return;
        LoadTable();
    }

    private void LoadTable()
    {
        if (_currentTableName is null) return;
        try
        {
            _currentTable = _db.GetTable(_currentTableName);
            RefreshGrid();
            BuildEditor();
        }
        catch (Exception ex)
        {
            DisplayAlert("Ошибка", ex.Message, "OK");
        }
    }

    private void RefreshGrid()
    {
        if (_currentTable is null) { DataView.ItemsSource = null; return; }

        var items = new List<RowItem>();
        foreach (DataRow r in _currentTable.Rows)
        {
            if (r.RowState == DataRowState.Deleted) continue; // удалённые не показываем
            var parts = _currentTable.Columns.Cast<DataColumn>()
                                        .Select(c => $"{c.ColumnName}={r[c]}");
            items.Add(new RowItem
            {
                Row = r,
                Id = r["id"],
                Display = string.Join(" | ", parts)
            });
        }
        DataView.ItemsSource = items;
    }

    private void BuildEditor()
    {
        EditorPanel.Clear();
        _editors.Clear();
        if (_currentTable is null) return;

        foreach (DataColumn c in _currentTable.Columns)
        {
            var h = new HorizontalStackLayout { Spacing = 6 };
            h.Add(new Label
            {
                Text = c.ColumnName,
                WidthRequest = 110,
                VerticalOptions = LayoutOptions.Center
            });
            var entry = new Entry { HorizontalOptions = LayoutOptions.Fill };
            h.Add(entry);
            _editors[c.ColumnName] = entry;
            EditorPanel.Add(h);
        }
    }

    private void OnRowSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not RowItem item || _currentTable is null) return;
        foreach (DataColumn c in _currentTable.Columns)
        {
            var v = item.Row[c];
            _editors[c.ColumnName].Text = v == DBNull.Value ? "" : v.ToString();
        }
    }

    private Dictionary<string, object?> ReadEditors()
    {
        var d = new Dictionary<string, object?>();
        foreach (var kv in _editors)
            d[kv.Key] = string.IsNullOrWhiteSpace(kv.Value.Text) ? null : kv.Value.Text;
        return d;
    }

    private void OnRefreshTable(object sender, EventArgs e) => LoadTable();

    private async void OnSaveTable(object sender, EventArgs e)
    {
        if (_currentTableName is null) return;
        try
        {
            int n = _db.SaveChanges(_currentTableName);
            await DisplayAlert("Готово", $"Применено изменений: {n}", "OK");
            LoadTable();
        }
        catch (Exception ex) { await DisplayAlert("Ошибка", ex.Message, "OK"); }
    }

    private async void OnInsert(object sender, EventArgs e)
    {
        if (_currentTableName is null) return;
        try
        {
            _db.InsertRow(_currentTableName, ReadEditors());
            if (DbService.ADAPTER_MODE) RefreshGrid(); else LoadTable();
            await DisplayAlert("OK", "Строка добавлена", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Ошибка", ex.Message, "OK"); }
    }

    private async void OnUpdate(object sender, EventArgs e)
    {
        if (_currentTableName is null || DataView.SelectedItem is not RowItem sel) return;
        try
        {
            _db.UpdateRow(_currentTableName, sel.Id, ReadEditors());
            if (DbService.ADAPTER_MODE) RefreshGrid(); else LoadTable();
            await DisplayAlert("OK", "Строка изменена", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Ошибка", ex.Message, "OK"); }
    }

    private async void OnDelete(object sender, EventArgs e)
    {
        if (_currentTableName is null || DataView.SelectedItem is not RowItem sel) return;
        bool ok = await DisplayAlert("Подтверждение", $"Удалить строку id={sel.Id}?", "Да", "Нет");
        if (!ok) return;
        try
        {
            _db.DeleteRow(_currentTableName, sel.Id);
            if (DbService.ADAPTER_MODE) RefreshGrid(); else LoadTable();
            await DisplayAlert("OK", "Строка удалена", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Ошибка", ex.Message, "OK"); }
    }
}

public class RowItem
{
    public DataRow Row { get; set; } = null!;
    public object Id { get; set; } = null!;
    public string Display { get; set; } = "";
}