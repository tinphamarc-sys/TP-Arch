using System;
using TPArch.Core.Walls;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Số đo hốc của lần đặt gần nhất, nhớ trên máy (AGENTS.md mục 22) — mặt bằng, mặt cắt, mặt đứng dùng chung.</summary>
    internal static class NicheTemplate
    {
        public const string StatePrefix = "walls.niche.";

        public static WallNiche Load()
        {
            WallNiche niche = WallNiche.CreateNew();
            niche.Width = ToolState.GetNumber(StatePrefix + "width", NicheRules.DefaultWidth);
            niche.Depth = ToolState.GetNumber(StatePrefix + "depth", NicheRules.DefaultDepth);
            niche.Sill = ToolState.GetNumber(StatePrefix + "sill", NicheRules.DefaultSill);
            niche.Height = ToolState.GetNumber(StatePrefix + "height", NicheRules.DefaultHeight);
            niche.LintelTop = ToolState.GetFlag(StatePrefix + "lintelTop", true);
            niche.LintelBottom = ToolState.GetFlag(StatePrefix + "lintelBottom", false);
            return NicheRules.Normalize(niche);
        }

        public static void Save(WallNiche niche)
        {
            if (niche is null)
            {
                throw new ArgumentNullException(nameof(niche));
            }

            ToolState.SetNumber(StatePrefix + "width", niche.Width);
            ToolState.SetNumber(StatePrefix + "depth", niche.Depth);
            ToolState.SetNumber(StatePrefix + "sill", niche.Sill);
            ToolState.SetNumber(StatePrefix + "height", niche.Height);
            ToolState.SetFlag(StatePrefix + "lintelTop", niche.LintelTop);
            ToolState.SetFlag(StatePrefix + "lintelBottom", niche.LintelBottom);
        }
    }
}
