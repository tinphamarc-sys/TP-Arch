using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.Module.Components.Commands;
using TPArch.UI.State;

namespace TPArch.Module.Components.Services
{
    /// <summary>Cho module Tường vẽ tường trên mặt cắt / mặt đứng bằng cùng một bộ vẽ (<see cref="ISectionDrawer"/>).</summary>
    internal sealed class SectionDrawer : ISectionDrawer
    {
        public bool Draw(string kind) => !DrawViews.IsPlan(DrawViewState.Current) && ComponentCommands.DrawSection(kind);

        public bool UseType(string kind, string typeId) => ComponentsRuntime.PartPanel?.UseType(kind, typeId) ?? false;
    }
}
