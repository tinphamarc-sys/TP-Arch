using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Cad.AutoCAD;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Rê đồ nội thất (R4b): BlockReference tạm theo con trỏ. Gần mặt tường (≤ max(600, sâu)) và đang bật "bám tường" → điểm chèn nằm trên
    /// mặt tường, đồ quay vào phòng; xa tường → theo con trỏ với góc tự xoay (từ khóa Xoay). Đổi đồ trên bảng nhỏ → <see cref="SetBlock"/>.
    /// </summary>
    internal sealed class FurnitureJig : EntityJig
    {
        public const string KeywordRotate = "Xoay";
        public const string KeywordFlip = "Lat";

        private readonly IReadOnlyList<Segment2> _faces;
        private Point3d _cursor;

        public FurnitureJig(ObjectId blockId, double depth, IReadOnlyList<Segment2> faces)
            : base(new BlockReference(Point3d.Origin, blockId))
        {
            _faces = faces ?? Array.Empty<Segment2>();
            Depth = depth;
        }

        public double Depth { get; set; }

        public bool SnapToWall { get; set; } = true;

        /// <summary>Góc khi đặt tự do (radian).</summary>
        public double FreeRotation { get; set; }

        /// <summary>Lật 180° quanh điểm chèn (đồ quay lưng vào tường đối diện, vd. ghế).</summary>
        public bool Flipped { get; set; }

        public bool OnWall { get; private set; }

        public BlockReference Reference => (BlockReference)Entity;

        public void SetBlock(ObjectId blockId, double depth)
        {
            Reference.BlockTableRecord = blockId;
            Depth = depth;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm chỗ đặt đồ (rê gần tường = áp tường), Enter xong")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
            };
            options.Keywords.AddKey(KeywordRotate, "X", "Xoay 90°");
            options.Keywords.AddKey(KeywordFlip, "L", "Lật 180°");
            options.AppendKeywordsToMessage = true;
            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Cancel || result.Status == PromptStatus.Error)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.OK;
            }

            if (result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            return SamplerStatus.OK;
        }

        protected override bool Update()
        {
            var cursor = new Vector2(_cursor.X, _cursor.Y);
            (Vector2 Point, double Rotation)? snap = SnapToWall ? FurnitureRules.SnapToWall(_faces, cursor, Math.Max(600, Depth)) : null;
            OnWall = snap.HasValue;
            Vector2 point = snap?.Point ?? cursor;
            double rotation = snap?.Rotation ?? FreeRotation;
            if (Flipped)
            {
                if (snap.HasValue)
                {
                    // Giữ nguyên chỗ chiếm: dời điểm chèn ra mép trước rồi quay 180° (mặt trước quay vào tường).
                    point += new Vector2(-Math.Sin(rotation), Math.Cos(rotation)) * Depth;
                }

                rotation += Math.PI;
            }
            Reference.Position = new Point3d(point.X, point.Y, 0);
            Reference.Rotation = rotation;
            return true;
        }
    }
}
