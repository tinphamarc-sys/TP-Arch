using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Rê cột theo con trỏ (R3a): trong bán kính hút quanh một giao trục → cột nhảy vào giao trục, xoay theo lưới, hiện tên "1-A";
    /// ngoài vùng hút → cột theo con trỏ. Từ khóa: Xoay (+90°), Truc (mọi giao trục trong khung). Kiểu đổi trên mini panel
    /// (<see cref="SetType"/>) — hình rê đổi ngay ở lần di chuột kế tiếp.
    /// </summary>
    internal sealed class ColumnJig : DrawJig
    {
        public const string KeywordRotate = "Xoay";
        public const string KeywordGrid = "Truc";

        private readonly IReadOnlyList<GridNode> _nodes;
        private readonly double _textHeight;
        private Point3d _cursor;
        private ColumnType _type;

        public ColumnJig(ColumnType type, IReadOnlyList<GridNode> nodes, double textHeight, Point3d start)
        {
            _type = type ?? throw new ArgumentNullException(nameof(type));
            _nodes = nodes ?? Array.Empty<GridNode>();
            _textHeight = textHeight > 0 ? textHeight : 250;
            _cursor = start;
        }

        /// <summary>Góc người dùng xoay thêm (radian, bội 90°) — cộng vào góc lưới.</summary>
        public double ExtraRotation { get; set; }

        /// <summary>Giao trục đang hút (null = đặt tự do).</summary>
        public GridNode? Node { get; private set; }

        public Vector2 Center => Node?.Point ?? new Vector2(_cursor.X, _cursor.Y);

        public double Rotation => ColumnRules.NormalizeAngle((Node?.Angle ?? 0) + ExtraRotation);

        /// <summary>Bán kính hút (mm): lớn hơn cột, tối thiểu 600.</summary>
        public double SnapRadius => Math.Max(600, 1.5 * Math.Max(_type.Width, _type.Depth));

        public void SetType(ColumnType type)
        {
            if (type != null)
            {
                _type = type;
            }
        }

        /// <summary>Cột sẽ đặt nếu bấm bây giờ.</summary>
        /// <summary>Cột tại chỗ con trỏ; hút trúng giao trục → gắn vào nút đó (G2b, <see cref="ColumnRules.Attach"/>).</summary>
        public Column Build()
        {
            Column column = ColumnRules.Create(_type, Center, Rotation, Node?.Name ?? string.Empty);
            ColumnRules.Attach(column, Node);
            return column;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm vị trí cột (hút giao trục), Enter xong")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
            };
            options.Keywords.AddKey(KeywordRotate, "X", "Xoay 90°");
            options.Keywords.AddKey(KeywordGrid, "T", "Trục (mọi giao trục trong khung)");
            DrawViewKeys.Add(options.Keywords, DrawViews.Plan);
            options.AppendKeywordsToMessage = true;

            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Cancel || result.Status == PromptStatus.Error)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.OK; // từ khóa / Enter: Editor.Drag trả về trạng thái đó cho lệnh
            }

            if (result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            Node = ColumnRules.Nearest(_nodes, new Vector2(_cursor.X, _cursor.Y), SnapRadius);
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            Column column = Build();
            WorldGeometry geometry = draw.Geometry;
            SubEntityTraits traits = draw.SubEntityTraits;
            traits.Color = (short)(Node.HasValue ? 4 : 2); // cyan khi hút giao trục, vàng khi tự do
            traits.FillType = Node.HasValue ? FillType.FillAlways : FillType.FillNever;

            if (column.Shape == ColumnShape.Round)
            {
                geometry.Circle(column.Center.ToPoint3d(), column.Width / 2, Vector3d.ZAxis);
            }
            else
            {
                var points = new Point3dCollection(ColumnRules.Corners(column).Select(p => p.ToPoint3d()).ToArray());
                geometry.Polygon(points);
            }

            traits.FillType = FillType.FillNever;
            if (Node.HasValue && Node.Value.Name.Length > 0)
            {
                double size = Math.Max(column.Width, column.Depth);
                Vector2 at = column.Center + new Vector2(size / 2 + _textHeight * 0.4, size / 2 + _textHeight * 0.4);
                geometry.Text(at.ToPoint3d(), Vector3d.ZAxis, Vector3d.XAxis, _textHeight, 1.0, 0.0, Node.Value.Name);
            }

            return true;
        }
    }
}
