using System;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Khai báo một nút ribbon. Nút chỉ GỌI LỆNH (<see cref="CommandName"/>), không chứa logic —
    /// nhờ đó UNDO, nhập điểm, chạy lại bằng Enter đều đúng như lệnh gõ tay.
    /// </summary>
    public sealed class RibbonButtonRegistration
    {
        public RibbonButtonRegistration(string panel, string text, string commandName, string? tooltip = null)
        {
            if (string.IsNullOrWhiteSpace(panel))
            {
                throw new ArgumentException("Thiếu tên panel.", nameof(panel));
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new ArgumentException("Thiếu chữ trên nút.", nameof(text));
            }

            if (string.IsNullOrWhiteSpace(commandName))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(commandName));
            }

            Panel = panel;
            Text = text;
            CommandName = commandName;
            Tooltip = tooltip;
        }

        /// <summary>Tên panel trong tab ribbon, vd. "Tường".</summary>
        public string Panel { get; }

        public string Text { get; }

        /// <summary>Tên lệnh AutoCAD, vd. "TPA_WALL_DRAW".</summary>
        public string CommandName { get; }

        public string? Tooltip { get; }
    }
}
