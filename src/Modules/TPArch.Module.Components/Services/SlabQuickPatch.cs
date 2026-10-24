using System.Collections.Generic;
using TPArch.Core.Components;

namespace TPArch.Module.Components.Services
{
    /// <summary>Một thay đổi từ mini panel sàn (R3c) — áp cho MỌI sàn đang chọn bằng TPA_SLAB_QUICKEDIT (một bước UNDO).</summary>
    public sealed class SlabQuickPatch
    {
        public string? TypeId { get; set; }

        /// <summary>true = cos mặt sàn theo tầng; false = nhập tay (<see cref="TopElevation"/>).</summary>
        public bool? TopByLevel { get; set; }

        public double? TopElevation { get; set; }

        public bool Delete { get; set; }

        internal void ApplyTo(Slab slab, IReadOnlyList<SlabType> types, LevelSpan? level)
        {
            if (TypeId != null && SlabRules.Find(types, TypeId) is SlabType type)
            {
                SlabRules.ApplyTo(type, slab);
            }

            if (TopByLevel.HasValue)
            {
                slab.TopByLevel = TopByLevel.Value;
            }

            if (TopElevation.HasValue)
            {
                slab.TopByLevel = false;
                slab.TopElevation = TopElevation.Value;
            }

            if (slab.TopByLevel && level != null)
            {
                SlabRules.ApplyLevel(slab, level.Id, level.Top);
            }
        }
    }
}
