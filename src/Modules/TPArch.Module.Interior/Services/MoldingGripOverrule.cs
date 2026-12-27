using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interior;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Tay nắm của chỉ trần: đang chọn cả dải thì chỉ MÉP hiện tay nắm — tay nắm của gân, nét lưng nằm sát mép, kéo nhầm là chỉ kéo riêng nét đó. Kéo mép thì các nét khác đi theo. Quét khung
    /// chọn riêng một nét (không có mép) → nét đó hiện tay nắm của chính nó như mọi polyline.
    /// </summary>
    internal sealed class MoldingGripOverrule : GripOverrule
    {
        private readonly MoldingPicker _picker;
        private bool _registered;

        private MoldingGripOverrule(MoldingPicker picker)
        {
            _picker = picker;
            SetXDataFilter(MoldingEntities.PartApp);
        }

        public static MoldingGripOverrule Create(MoldingPicker picker)
        {
            var overrule = new MoldingGripOverrule(picker);
            AddOverrule(RXObject.GetClass(typeof(Polyline)), overrule, false);
            Overruling = true;
            overrule._registered = true;
            return overrule;
        }

        public void Remove()
        {
            if (!_registered)
            {
                return;
            }

            _registered = false;
            try
            {
                RemoveOverrule(RXObject.GetClass(typeof(Polyline)), this);
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        public override void GetGripPoints(Entity entity, GripDataCollection grips, double curViewUnitSize, int gripSize, Vector3d curViewDir, GetGripPointsFlags bitFlags)
        {
            if (!_picker.HasEdgeOf(entity))
            {
                base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags);
            }
        }
    }
}
