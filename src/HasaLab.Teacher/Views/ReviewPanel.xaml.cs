using System.Windows;
using System.Windows.Controls;
using HasaLab.Student.Editor;
using HasaLab.Teacher.ViewModels;

namespace HasaLab.Teacher.Views;

/// <summary>The review screen; the code shows the line comments as HASA Student's markers (gutter dots, tinted lines, hover text).</summary>
public partial class ReviewPanel : UserControl
{
    private readonly CodeMarkerRenderer _markers;
    private readonly CodeMarkerMargin _margin = new();

    public ReviewPanel()
    {
        InitializeComponent();
        _markers = new CodeMarkerRenderer(ReviewCode.TextArea.TextView);
        ReviewCode.TextArea.TextView.BackgroundRenderers.Add(_markers);
        ReviewCode.TextArea.LeftMargins.Insert(0, _margin);
        CodeMarkerToolTips.Attach(ReviewCode, _margin);
        ReviewCode.TextArea.Caret.PositionChanged += (_, _) =>
        {
            if (DataContext is ReviewViewModel vm) vm.CaretLine = ReviewCode.TextArea.Caret.Line;
        };
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ReviewViewModel old) old.PropertyChanged -= OnReviewChanged;
        var vm = e.NewValue as ReviewViewModel;
        if (vm is not null) vm.PropertyChanged += OnReviewChanged;
        _markers.Markers = vm?.Markers;
        _margin.Markers = vm?.Markers;
    }

    /// <summary>Another student's work starts at the top of the feedback.</summary>
    private void OnReviewChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReviewViewModel.SelectedRow)) FeedbackScroll.ScrollToTop();
    }
}
