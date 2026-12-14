using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Đặt cửa kéo ra từ ô mẫu trên mini panel cửa (14/12 — spec walls/door-views.md "Kéo cửa từ ô mẫu"): bản chèn tạm của block cửa theo con trỏ (bắt điểm như INSERT), từ khóa
    /// X xoay 90°, L lật trái phải; bấm = đặt, Space / Enter = xong, Esc = hủy.
    /// </summary>
    internal sealed class FreeDoorJig : EntityJig
    {
        public const string KeywordRotate = "Xoay";
        public const string KeywordFlip = "Lat";

        private Point3d _cursor;

        public FreeDoorJig(ObjectId blockId, Point3d start, double rotation, bool flipped)
            : base(new BlockReference(start, blockId) { Rotation = rotation, ScaleFactors = new Scale3d(flipped ? -1 : 1, 1, 1) })
        {
            _cursor = start;
        }

        public BlockReference Reference => (BlockReference)Entity;

        public Point3d Point => _cursor;

        public double Rotation
        {
            get => Reference.Rotation;
            set => Reference.Rotation = value;
        }

        public bool Flipped
        {
            get => Reference.ScaleFactors.X < 0;
            set => Reference.ScaleFactors = new Scale3d(value ? -1 : 1, 1, 1);
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm chỗ đặt cửa, Space xong")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
            };
            options.Keywords.AddKey(KeywordRotate, "X", "Xoay 90°");
            options.Keywords.AddKey(KeywordFlip, "L", "Lật");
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
            Reference.Position = _cursor;
            return true;
        }
    }
}
