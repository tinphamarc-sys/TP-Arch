using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Mở để ghi một đối tượng đang mở đọc, kể cả khi layer của nó đang KHÓA. Khóa layer là để lệnh AutoCAD khỏi chạm nhầm; món tool đang giữ vẫn phải đi theo thứ nó bám
    /// (bóng theo trục, dữ liệu trên nét…). <c>UpgradeOpen</c> một mình thì ném <c>eOnLockedLayer</c> làm hỏng cả lượt đồng bộ.
    /// </summary>
    public static class EntityOpening
    {
        public static T ForWriting<T>(this Transaction tr, T obj)
            where T : DBObject
        {
            if (obj.IsWriteEnabled)
            {
                return obj;
            }

            try
            {
                obj.UpgradeOpen();
                return obj;
            }
            catch (Exception ex) when (ex.ErrorStatus == ErrorStatus.OnLockedLayer)
            {
                return (T)tr.GetObject(obj.ObjectId, OpenMode.ForWrite, false, true);
            }
        }
    }
}
