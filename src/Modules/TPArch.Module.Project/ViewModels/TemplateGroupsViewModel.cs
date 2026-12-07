using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một dòng tick của bảng nạp template: nhóm + tóm tắt thứ sẽ lấy.</summary>
    public sealed class TemplateGroupRow : ObservableObject
    {
        private readonly Action _changed;
        private bool _isOn;

        internal TemplateGroupRow(TemplateGroupInfo info, bool isOn, Action changed)
        {
            Id = info.Id;
            Title = info.Title;
            Summary = info.Summary;
            _isOn = isOn;
            _changed = changed;
        }

        public string Id { get; }

        public string Title { get; }

        public string Summary { get; }

        public bool IsOn
        {
            get => _isOn;
            set
            {
                if (SetProperty(ref _isOn, value))
                {
                    _changed();
                }
            }
        }
    }

    /// <summary>
    /// Bảng tick nhóm khi nạp template dự án / về gốc / khôi phục bản sao lưu (V5, spec docs/specs/ui/free-drawing.md câu 5): nhóm tick lấy theo template, nhóm bỏ tick giữ
    /// của bản vẽ. Tick nhớ trên máy theo NHÓM BỎ (AGENTS mục 22 — khóa <c>project.template.off</c>; lần đầu: mọi nhóm trừ Bảng cao độ); khôi phục bản sao lưu luôn tick hết.
    /// </summary>
    public sealed class TemplateGroupsViewModel : ObservableObject
    {
        internal const string OffKey = "project.template.off";

        private const string Never = "?";

        private readonly bool _remember;
        private string _error = string.Empty;

        internal TemplateGroupsViewModel(string title, string okText, string hint, IReadOnlyList<TemplateGroupInfo> groups, bool remember)
        {
            Title = title;
            OkText = okText;
            Hint = hint;
            _remember = remember;
            string stored = remember ? ToolState.GetString(OffKey, Never) : Never;
            IEnumerable<string>? off = stored == Never ? null : stored.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> ticked = remember ? ProjectTemplates.Ticked(groups, off) : groups.Select(g => g.Id).ToList();
            foreach (TemplateGroupInfo group in groups)
            {
                Rows.Add(new TemplateGroupRow(group, ticked.Contains(group.Id), () => Error = string.Empty));
            }
        }

        public string Title { get; }

        public string OkText { get; }

        /// <summary>Dòng nhắc chân bảng.</summary>
        public string Hint { get; }

        /// <summary>Dòng nhắc đang hiện — có lỗi thì lỗi thay chỗ.</summary>
        public string ShownHint => HasError ? string.Empty : Hint;

        public ObservableCollection<TemplateGroupRow> Rows { get; } = new ObservableCollection<TemplateGroupRow>();

        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value))
                {
                    OnPropertyChanged(nameof(HasError));
                    OnPropertyChanged(nameof(ShownHint));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        /// <summary>Các nhóm đã tick (theo thứ tự bảng); chưa tick nhóm nào → null + lời báo.</summary>
        public IReadOnlyList<string>? TryBuild()
        {
            List<string> ticked = Rows.Where(r => r.IsOn).Select(r => r.Id).ToList();
            if (ticked.Count == 0)
            {
                Error = "Tick ít nhất một nhóm";
                return null;
            }

            if (_remember)
            {
                // Nhớ nhóm BỎ tick: nhóm template này không có thì giữ lựa chọn cũ của nó.
                string stored = ToolState.GetString(OffKey, Never);
                var off = new HashSet<string>(stored == Never
                    ? TemplateGroups.All.Where(g => !TemplateGroups.OnByDefault(g))
                    : stored.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                foreach (TemplateGroupRow row in Rows)
                {
                    if (row.IsOn)
                    {
                        off.Remove(row.Id);
                    }
                    else
                    {
                        off.Add(row.Id);
                    }
                }

                ToolState.SetString(OffKey, string.Join(",", TemplateGroups.All.Where(off.Contains)));
            }

            return ticked;
        }
    }
}
