using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using ISPU_Alarm.AppCore.Enums;
using ISPU_Alarm.AppCore.Interfaces.DTO;
using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.Helpers;
using ISPU_Alarm.Resources.Strings;

namespace ISPU_Alarm.PL.ViewModels;

public class ReportsViewModel : INotifyPropertyChanged
{
    private readonly IReportsService _service;
    private CancellationTokenSource? _operation;
    private string _from = "";
    private string _through = "";
    private bool _refresh;

    public event PropertyChangedEventHandler? PropertyChanged;
    public ReportPeriod? Period { get; private set; }
    public ReportDto? Report { get; private set; }
    public bool Custom => Period == ReportPeriod.CUSTOM;
    public bool Busy => _operation != null;
    public bool CanBuild => Custom && !Busy;
    public string Status { get; private set; } = "";
    public bool HasStatus => Status.Length > 0;
    public ICommand SelectCommand { get; }
    public Command BuildCommand { get; }
    public Command CancelCommand { get; }

    public ReportsViewModel(IReportsService service)
    {
        _service = service;
        SelectCommand = new Command<ReportPeriod>(async period =>
        {
            if (Period == period && (Busy || Custom)) return;
            Select(period);
            if (!Custom) await LoadAsync();
        });
        BuildCommand = new Command(async () => await LoadAsync(), () => CanBuild);
        CancelCommand = new Command(Cancel, () => Busy);
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Select(ReportPeriod? period)
    {
        Clear();
        if (Period == period) return;
        Period = period;
        Changed(nameof(Period));
        Changed(nameof(Custom));
        Changed(nameof(CanBuild));
        BuildCommand.ChangeCanExecute();
    }

    public void Reset()
    {
        Select(null);
        _from = _through = "";
        _refresh = false;
    }

    public void SetDates(string from, string through)
    {
        if (_from == from && _through == through) return;
        _from = from;
        _through = through;
        if (Custom) Clear();
    }

    public void Leave()
    {
        _refresh = Report != null || Busy;
        Clear();
    }

    public Task ShowAsync()
    {
        if (!_refresh) return Task.CompletedTask;
        _refresh = false;
        return LoadAsync();
    }

    private void Clear()
    {
        Cancel();
        SetStatus("");
        if (Report == null) return;
        Report = null;
        Changed(nameof(Report));
    }

    private void SetStatus(string text)
    {
        if (Status == text) return;
        Status = text;
        Changed(nameof(Status));
        Changed(nameof(HasStatus));
    }

    private void SetOperation(CancellationTokenSource? operation)
    {
        _operation = operation;
        Changed(nameof(Busy));
        CancelCommand.ChangeCanExecute();
        Changed(nameof(CanBuild));
        BuildCommand.ChangeCanExecute();
    }

    public void Cancel()
    {
        if (_operation == null) return;
        var operation = _operation;
        SetOperation(null);
        operation.Cancel();
        SetStatus("");
    }

    public async Task LoadAsync()
    {
        if (Busy || Period is not ReportPeriod period) return;
        Clear();
        DateOnly? from = null, through = null;
        if (Custom)
        {
            if (!DateOnly.TryParseExact(_from, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                !DateOnly.TryParseExact(_through, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
            {
                SetStatus(UiMessages.InvalidDate);
                return;
            }
            if (start > end)
            {
                SetStatus(UiMessages.InvalidPeriodBounds);
                return;
            }
            from = start;
            through = end;
        }

        using var operation = new CancellationTokenSource();
        SetOperation(operation);
        SetStatus(Reports.Building);
        try
        {
            var result = await _service.BuildReportAsync(period, from, through, operation.Token);
            if (_operation != operation) return;
            Report = result;
            SetStatus("");
            Changed(nameof(Report));
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (_operation == operation) SetStatus(ErrorMessages.Describe(ex));
        }
        finally
        {
            if (_operation == operation) SetOperation(null);
        }
    }
}
