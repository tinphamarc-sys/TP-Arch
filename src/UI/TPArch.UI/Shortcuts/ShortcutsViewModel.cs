using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using TPArch.Core.Shortcuts;
using TPArch.UI.Mvvm;

namespace TPArch.UI.Shortcuts
{
    /// <summary>
    /// Bảng Phím tắt (spec docs/specs/ui/shortcuts.md): gõ tắt cho từng lệnh TP-Arch + phím một chạm trong lúc vẽ. Lỗi (trùng, sai dạng) chặn Lưu;
    /// trùng gõ tắt của AutoCAD chỉ cảnh báo (khối TP-Arch ở cuối acad.pgp nên thắng). Không gọi AutoCAD — lệnh TPA_SHORTCUTS lưu kết quả.
    /// </summary>
    public sealed class ShortcutsViewModel : ObservableObject
    {
        private readonly IReadOnlyDictionary<string, string> _acadAliases;
        private string _filter = string.Empty;
        private string _errors = string.Empty;
        private string _warnings = string.Empty;

        /// <param name="catalog">Lệnh có thể gán: (nhóm, tên, lệnh).</param>
        public ShortcutsViewModel(IEnumerable<(string Group, string Label, string Command)> catalog, ShortcutSet current,
            IReadOnlyDictionary<string, string>? acadAliases)
        {
            _acadAliases = acadAliases ?? new Dictionary<string, string>();
            Load(catalog ?? Enumerable.Empty<(string, string, string)>(), current ?? ShortcutRules.Defaults());
            CommandsView = CollectionViewSource.GetDefaultView(Commands);
            CommandsView.Filter = o => o is AliasRow row && Matches(row);
            ResetCommand = new RelayCommand(() =>
            {
                ShortcutSet defaults = ShortcutRules.Defaults();
                foreach (AliasRow row in Commands)
                {
                    row.Alias = defaults.Aliases.FirstOrDefault(a => a.Command == row.Command)?.Alias ?? string.Empty;
                }

                foreach (KeyRow row in Keys)
                {
                    row.Key = ShortcutRules.KeyOf(defaults, row.Id);
                }
            });
            Validate();
        }

        public ObservableCollection<AliasRow> Commands { get; } = new ObservableCollection<AliasRow>();

        public ICollectionView CommandsView { get; }

        public ObservableCollection<KeyRow> Keys { get; } = new ObservableCollection<KeyRow>();

        /// <summary>Lọc theo tên lệnh / gõ tắt.</summary>
        public string Filter
        {
            get => _filter;
            set
            {
                if (SetProperty(ref _filter, value ?? string.Empty))
                {
                    CommandsView.Refresh();
                }
            }
        }

        /// <summary>Lỗi chặn Lưu (rỗng = ổn).</summary>
        public string Errors
        {
            get => _errors;
            private set
            {
                if (SetProperty(ref _errors, value))
                {
                    OnPropertyChanged(nameof(CanSave));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>Cảnh báo (đè gõ tắt AutoCAD) — vẫn lưu được.</summary>
        public string Warnings
        {
            get => _warnings;
            private set => SetProperty(ref _warnings, value);
        }

        public bool CanSave => _errors.Length == 0;

        public ICommand ResetCommand { get; }

        /// <summary>Bộ phím tắt theo bảng (gõ tắt rỗng = bỏ).</summary>
        public ShortcutSet Build()
        {
            var set = new ShortcutSet();
            foreach (AliasRow row in Commands.Where(r => r.Alias.Length > 0))
            {
                set.Aliases.Add(new CommandAlias(row.Alias, row.Command));
            }

            foreach (KeyRow row in Keys)
            {
                set.Keys.Add(new ToolKey(row.Id, row.Key));
            }

            return set;
        }

        private void Load(IEnumerable<(string Group, string Label, string Command)> catalog, ShortcutSet current)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rows = new List<AliasRow>();
            foreach ((string group, string label, string command) in catalog)
            {
                if (!string.IsNullOrWhiteSpace(command) && seen.Add(command))
                {
                    rows.Add(new AliasRow(group, label, command, Validate));
                }
            }

            foreach ((string _, string command, string label) in ShortcutRules.DefaultAliases.Where(d => seen.Add(d.Command)))
            {
                rows.Add(new AliasRow("Khác", label, command, Validate));
            }

            foreach (CommandAlias alias in current.Aliases.Where(a => seen.Add(a.Command)))
            {
                rows.Add(new AliasRow("Khác", alias.Command, alias.Command, Validate));
            }

            foreach (AliasRow row in rows)
            {
                row.SetQuietly(current.Aliases.FirstOrDefault(a => string.Equals(a.Command, row.Command, StringComparison.OrdinalIgnoreCase))?.Alias ?? string.Empty);
                Commands.Add(row);
            }

            foreach (var action in ToolActions.All)
            {
                Keys.Add(new KeyRow(action.Id, action.Name, action.Tool, ShortcutRules.KeyOf(current, action.Id), Validate));
            }
        }

        private bool Matches(AliasRow row)
        {
            string f = _filter.Trim();
            return f.Length == 0
                || row.Label.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0
                || row.Group.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0
                || row.Alias.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Validate()
        {
            ShortcutSet set = Build();
            List<string> errors = ShortcutRules.Problems(set);
            Errors = string.Join("\n", errors);
            Warnings = string.Join("\n", ShortcutRules.Problems(set, _acadAliases).Except(errors));
        }
    }

    /// <summary>Một lệnh trên bảng Phím tắt.</summary>
    public sealed class AliasRow : ObservableObject
    {
        private readonly Action _changed;
        private string _alias = string.Empty;

        internal AliasRow(string group, string label, string command, Action changed)
        {
            Group = group ?? string.Empty;
            Label = string.IsNullOrWhiteSpace(label) ? command : label;
            Command = command;
            _changed = changed;
        }

        public string Group { get; }

        public string Label { get; }

        public string Command { get; }

        /// <summary>Gõ tắt (chữ hoa, rỗng = không gán).</summary>
        public string Alias
        {
            get => _alias;
            set
            {
                if (SetProperty(ref _alias, ShortcutRules.NormalizeAlias(value)))
                {
                    _changed();
                }
            }
        }

        internal void SetQuietly(string alias) => _alias = ShortcutRules.NormalizeAlias(alias);
    }

    /// <summary>Một thao tác trong lệnh trên bảng Phím tắt.</summary>
    public sealed class KeyRow : ObservableObject
    {
        private readonly Action _changed;
        private string _key;

        internal KeyRow(string id, string name, string tool, string key, Action changed)
        {
            Id = id;
            Name = name;
            Tool = tool;
            _key = key;
            _changed = changed;
        }

        public string Id { get; }

        public string Name { get; }

        public string Tool { get; }

        public string Key
        {
            get => _key;
            set
            {
                if (SetProperty(ref _key, ShortcutRules.NormalizeKey(value)))
                {
                    _changed();
                }
            }
        }
    }
}
