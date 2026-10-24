using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>Rê khung giấy (W × H) theo con trỏ — con trỏ ở tâm khung — rồi bấm để đặt.</summary>
    internal sealed class SheetJig : EntityJig
    {
        private readonly double _width;
        private readonly double _height;
        private Point3d _center;

        public SheetJig(double width, double height, Point3d start)
            : base(CreateRectangle(width, height))
        {
            _width = width;
            _height = height;
            _center = start;
            Move();
        }

        /// <summary>Góc trái dưới khung theo vị trí bấm.</summary>
        public Point3d Origin => new Point3d(_center.X - (_width / 2), _center.Y - (_height / 2), 0);

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm đặt khung bản vẽ (con trỏ ở tâm khung): ")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NoZeroResponseAccepted,
            };
            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Value.DistanceTo(_center) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _center = result.Value;
            return SamplerStatus.OK;
        }

        protected override bool Update()
        {
            Move();
            return true;
        }

        private void Move()
        {
            var polyline = (Polyline)Entity;
            Point3d o = Origin;
            polyline.SetPointAt(0, new Point2d(o.X, o.Y));
            polyline.SetPointAt(1, new Point2d(o.X + _width, o.Y));
            polyline.SetPointAt(2, new Point2d(o.X + _width, o.Y + _height));
            polyline.SetPointAt(3, new Point2d(o.X, o.Y + _height));
        }

        private static Polyline CreateRectangle(double width, double height)
        {
            var polyline = new Polyline(4) { Closed = true };
            polyline.AddVertexAt(0, Point2d.Origin, 0, 0, 0);
            polyline.AddVertexAt(1, new Point2d(width, 0), 0, 0, 0);
            polyline.AddVertexAt(2, new Point2d(width, height), 0, 0, 0);
            polyline.AddVertexAt(3, new Point2d(0, height), 0, 0, 0);
            return polyline;
        }
    }
}
