using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Module.Project.Commands;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một thẻ cao độ đã lưu ★ trên tab Trục &amp; Cos: hình + tên + tóm tắt; bấm = vẽ bộ cos (bấm 2 điểm), thùng rác = xóa khỏi thư viện.</summary>
    public sealed class SavedLevelCard
    {
        private readonly IReadOnlyList<BuildingLevel> _levels;
        private ImageSource? _thumbnail;

        public SavedLevelCard(string name, IReadOnlyList<BuildingLevel> levels, ICommand place, ICommand remove, bool pinned, ICommand pin)
        {
            Name = name;
            _levels = levels;
            Summary = PersonalLevelLibrary.CardSummary(levels);
            PlaceCommand = place;
            RemoveCommand = remove;
            IsPinned = pinned;
            PinCommand = pin;
        }

        public string Name { get; }

        public string Summary { get; }

        public string Tip => $"Vẽ cao độ \"{Name}\" — {PersonalLevelLibrary.Summary(_levels)}";

        /// <summary>Hình vẽ khi thẻ hiện lần đầu (không vẽ cả thư viện lúc mở tab — AGENTS mục 33).</summary>
        public ImageSource Thumbnail => _thumbnail ??= Views.ElevationPreview.RenderCard(_levels);

        public ICommand PlaceCommand { get; }

        public ICommand RemoveCommand { get; }

        /// <summary>Ghim (kiểu C 15/12): hệ dùng chung — bảng Vẽ lưới / Vẽ cao độ mở sẵn mẫu này. Bấm lại = bỏ ghim.</summary>
        public bool IsPinned { get; }

        public ICommand PinCommand { get; }
    }

    /// <summary>
    /// Cao độ đã lưu ★ (13/12, như Lưới đã lưu V4-3 — spec free-drawing "Cao độ như lưới trục"): chỉ bộ trục cos người dùng bấm ★ Lưu trên mini panel mới thành thẻ; sắp theo
    /// tên. File trên máy (%AppData%\TPArch\Levels) — dùng được ở mọi bản vẽ. Đọc lại khi lệnh ★ Lưu báo.
    /// </summary>
    public sealed class LevelLibraryViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private readonly ILevelTemplateStore _store;

        internal LevelLibraryViewModel(ICommandSender commands, ILevelTemplateStore? store = null)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _store = store ?? FileLevelTemplateStore.Default;
            ProjectCommands.LevelLibraryChanged += Reload;
            Reload();
        }

        public ObservableCollection<SavedLevelCard> Cards { get; } = new ObservableCollection<SavedLevelCard>();

        public bool IsEmpty => Cards.Count == 0;

        public void Reload()
        {
            Cards.Clear();
            PersonalLevelLibrary library = _store.Load();
            string pinned = ToolState.GetString(LevelQuickViewModel.KeyTemplate, string.Empty);
            foreach (PersonalLevelTemplate template in library.Templates
                .OrderBy(t => pinned == PersonalLevelLibrary.Marker + t.Name ? 0 : 1)
                .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                string name = template.Name;
                Cards.Add(new SavedLevelCard(name, template.Levels,
                    new RelayCommand(() => Place(name)),
                    new RelayCommand(() => Remove(name)),
                    pinned == PersonalLevelLibrary.Marker + name,
                    new RelayCommand(() => Pin(name))));
            }

            OnPropertyChanged(nameof(IsEmpty));
        }

        /// <summary>Ghim = mẫu mặc định của bảng Vẽ (cùng khóa nhớ "mẫu lần trước" của bảng đó); bấm lại = bỏ ghim.</summary>
        private void Pin(string name)
        {
            string label = PersonalLevelLibrary.Marker + name;
            ToolState.SetString(LevelQuickViewModel.KeyTemplate, ToolState.GetString(LevelQuickViewModel.KeyTemplate, string.Empty) == label ? string.Empty : label);
            Reload();
        }

        private void Place(string name)
        {
            ProjectCommands.PendingLevelTemplate = name;
            _commands.Send(ProjectCommandNames.LevelPlace);
        }

        private void Remove(string name)
        {
            PersonalLevelLibrary library = _store.Load();
            if (!library.Remove(name))
            {
                Reload();
                return;
            }

            _store.Save(library);
            Toasts.Success($"Đã xóa \"{name}\" khỏi cao độ đã lưu (trục cos trên bản vẽ giữ nguyên)");
            Reload();
        }
    }
}
