using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Khối "Quy trình" trên tab Dự án (Quy chuẩn UI v2 — F3): 8 bước, bước nào có dữ liệu là xong, bước kế tiếp sáng cam; bấm → mở tab đó.
    /// Số liệu đếm ở <c>Services/WorkflowWatcher</c> (đọc bản vẽ, chỉ khi tab đang hiện); logic ở Core <see cref="WorkflowProgress"/>.
    /// </summary>
    public sealed class WorkflowViewModel : ObservableObject
    {
        private string _summary = string.Empty;
        private double _fraction;

        public WorkflowViewModel(Action<string> openTab)
        {
            Action<string> open = openTab ?? throw new ArgumentNullException(nameof(openTab));
            OpenCommand = new RelayCommand(p =>
            {
                if (p is WorkflowStepItem step)
                {
                    open(step.TabId);
                }
            });
            Update(new WorkflowFacts());
        }

        /// <summary>Tab Dự án đang hiện (view báo) — chỉ khi đó mới đếm.</summary>
        public event EventHandler? ShownChanged;

        public ObservableCollection<WorkflowStepItem> Steps { get; } = new ObservableCollection<WorkflowStepItem>();

        /// <summary>"3 / 8 bước".</summary>
        public string Summary
        {
            get => _summary;
            private set => SetProperty(ref _summary, value);
        }

        /// <summary>Phần đã xong 0–1 (thanh tiến độ mảnh).</summary>
        public double Fraction
        {
            get => _fraction;
            private set => SetProperty(ref _fraction, value);
        }

        public bool IsShown { get; private set; }

        public ICommand OpenCommand { get; }

        public void SetShown(bool shown)
        {
            if (IsShown == shown)
            {
                return;
            }

            IsShown = shown;
            ShownChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Update(WorkflowFacts facts)
        {
            IReadOnlyList<WorkflowStep> steps = WorkflowProgress.Evaluate(facts);
            Steps.Clear();
            foreach (WorkflowStep step in steps)
            {
                Steps.Add(new WorkflowStepItem(step));
            }

            int done = WorkflowProgress.DoneCount(steps);
            Summary = done + " / " + steps.Count + " bước";
            Fraction = steps.Count == 0 ? 0 : (double)done / steps.Count;
        }
    }

    /// <summary>Một dòng bước quy trình.</summary>
    public sealed class WorkflowStepItem
    {
        public WorkflowStepItem(WorkflowStep step)
        {
            Name = step.Name;
            Note = step.Note;
            TabId = step.TabId;
            TabName = step.TabName;
            IsDone = step.State == WorkflowStepState.Done;
            IsCurrent = step.State == WorkflowStepState.Current;
        }

        public string Name { get; }

        public string Note { get; }

        public string TabId { get; }

        public string TabName { get; }

        public bool IsDone { get; }

        public bool IsCurrent { get; }

        public string Tip => "Mở tab " + TabName;
    }
}
