using ISPU_Alarm.AppCore.Interfaces.Services;
using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Views;

public partial class QuestionnairePage : ContentPage
{
    private readonly QuestionnaireForm _form;
    private bool _initialized;

    public QuestionnairePage(IQuestionnaireService questionnaireService, IScheduleService scheduleService)
    {
        InitializeComponent();
        _form = new QuestionnaireForm(new QuestionnaireViewModel(questionnaireService, scheduleService), this);
        Content = _form;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_initialized || _form.Busy) return;
        try
        {
            await _form.InitializeAsync();
            _initialized = true;
        }
        catch (Exception ex) { await DisplayAlertAsync("Ошибка", ex.Message, "ОК"); }
    }
}
