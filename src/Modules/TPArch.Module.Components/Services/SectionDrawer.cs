using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.Module.Components.Commands;
using TPArch.UI.State;

namespace TPArch.Module.Components.Services
{
    /// <summary>Cho module Tường, module Công trình (trần) vẽ trên mặt cắt / mặt đứng bằng cùng một bộ vẽ (<see cref="ISectionDrawer"/>).</summary>
    internal sealed class SectionDrawer : ISectionDrawer
    {
        public bool Draw(string kind, string typeId = "")
        {
            if (DrawViews.IsPlan(DrawViewState.Current))
            {
                return false;
            }

            SectionTypeSource.Use(kind, typeId);
            return ComponentCommands.DrawSection(kind);
        }

        public bool UseType(string kind, string typeId) => ComponentsRuntime.PartPanel?.UseType(kind, typeId) ?? false;
    }
}
