using System;
using System.Collections.Generic;
using TPArch.Core.Abstractions;
using TPArch.UI.QuickPanel;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// <see cref="ITempDimEditor"/> cho module khác (spec deploy-components "Sửa nét trần bằng dim ảo"): cùng hình dim tạm (<see cref="TempDimDisplay"/>) và cùng cách gõ số
    /// (<see cref="TempDimInput"/> — bấm số / Tab → <see cref="DimInputBox"/>) như khi sửa tường; gõ số gọi hàm của module đó.
    /// </summary>
    internal sealed class TempDimEditorService : ITempDimEditor
    {
        public void Show(IReadOnlyList<TempDim> dims, double textHeight, Action<int, double> commit)
        {
            if (commit is null || dims is null || dims.Count == 0)
            {
                TempDimDisplay.ClearExternal();
                return;
            }

            TempDimDisplay.ShowExternal(dims, textHeight, commit);
        }

        public void Clear()
        {
            DimInputBox.Close();
            TempDimDisplay.ClearExternal();
        }
    }
}
