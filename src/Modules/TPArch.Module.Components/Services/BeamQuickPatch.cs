using System.Collections.Generic;
using TPArch.Core.Components;

namespace TPArch.Module.Components.Services
{
    /// <summary>Một thay đổi từ mini panel dầm (R3b) — áp cho MỌI dầm đang chọn bằng TPA_BEAM_QUICKEDIT (một bước UNDO).</summary>
    public sealed class BeamQuickPatch
    {
        public string? TypeId { get; set; }

        /// <summary>Lệch tim tuyệt đối (mm).</summary>
        public double? Offset { get; set; }

        /// <summary>Đổi phía lệch (lệch = −lệch).</summary>
        public bool FlipOffset { get; set; }

        /// <summary>Chiều dài mới (giữ điểm đầu).</summary>
        public double? Length { get; set; }

        public bool Delete { get; set; }

        /// <summary>Đặt dầm theo bước "dầm biên": thân dầm nằm hẳn một phía trục (lệch = ± b/2), dấu theo phía đang lệch.</summary>
        public bool AlignFace { get; set; }

        internal void ApplyTo(Beam beam, IReadOnlyList<BeamType> types, LevelSpan? level)
        {
            if (TypeId != null && BeamRules.Find(types, TypeId) is BeamType type)
            {
                BeamRules.ApplyTo(type, beam);
            }

            if (Offset.HasValue)
            {
                beam.Offset = Offset.Value;
            }

            if (FlipOffset)
            {
                beam.Offset = -beam.Offset;
            }

            if (AlignFace)
            {
                beam.Offset = (beam.Offset < 0 ? -1 : 1) * beam.Width / 2;
            }

            if (Length.HasValue)
            {
                BeamRules.SetAxisLength(beam, Length.Value); // dầm cong: dài theo cung (G7)
            }

            if (beam.TopByLevel && level != null)
            {
                BeamRules.ApplyLevel(beam, level.Id, level.Top);
            }
        }
    }
}
