using Autodesk.AutoCAD.DatabaseServices;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đối tượng có nằm thẳng trong Model / Layout không. Ctrl+V (PASTECLIP) dán vào một block TẠM, tách ra Model rồi xóa block tạm: sự kiện "vừa thêm" có cả nét trong block tạm —
    /// nét đó chưa bị xóa nhưng block chủ đã xóa, mở block chủ bằng <c>GetObject(id, mode)</c> ném <c>eWasErased</c> (09/12: lỗi này làm bỏ qua bước nhận bộ vừa dán → bộ vẽ lại
    /// ở toạ độ file cũ). Mở chủ với <c>openErased</c> rồi xét <c>IsErased</c>.
    /// </summary>
    internal static class DeployOwners
    {
        public static bool InLayout(Transaction tr, Entity entity)
        {
            if (entity is null || entity.IsErased || entity.OwnerId.IsNull || entity.OwnerId.IsErased)
            {
                return false;
            }

            return tr.GetObject(entity.OwnerId, OpenMode.ForRead, true) is BlockTableRecord owner && !owner.IsErased && owner.IsLayout;
        }
    }
}
