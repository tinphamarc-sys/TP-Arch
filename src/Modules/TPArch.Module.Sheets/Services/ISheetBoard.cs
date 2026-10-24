using System;
using System.Collections.Generic;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>Phần <see cref="SheetService"/> tab cần — tách interface để ViewModel không chạm AutoCAD.</summary>
    internal interface ISheetBoard
    {
        event EventHandler? Changed;

        event EventHandler<long>? Highlighted;

        IReadOnlyList<SheetItem> Items { get; }

        long CurrentHandle { get; set; }

        long PendingGoto { get; set; }

        long PendingEdit { get; set; }

        (long Handle, int Direction) PendingMove { get; set; }
    }
}
