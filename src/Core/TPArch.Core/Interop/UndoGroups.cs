using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Sổ bước UNDO của một bản vẽ: lệnh người dùng + các lệnh tool tự chạy NGAY SAU nó (đồng bộ sau ERASE / MOVE, cập nhật bảng, áp grip…)
    /// = MỘT thao tác. AutoCAD ghi mỗi lệnh một bước nên Ctrl+Z (U) chỉ lùi lệnh tự chạy → sổ cho biết cần lùi thêm mấy bước để hết thao tác;
    /// Ctrl+Y (MREDO 1) tương tự.
    /// <list type="bullet">
    /// <item>Cuộn chuột / pan ngoài lệnh cũng là một bước của AutoCAD (INTELLIZOOM, các lần liền nhau gộp một) → <see cref="View"/>.</item>
    /// <item>Mỗi bước nhớ "có sửa đối tượng không"; U / MREDO của người dùng sửa khác điều sổ chờ → sổ lệch ngăn UNDO thật → <see cref="Forget"/>.</item>
    /// <item>Không chắc (sửa ngoài lệnh, UNDO có số, LISP sửa bản vẽ) → <see cref="Forget"/>: lùi như AutoCAD thường, không bao giờ lùi quá thao tác.</item>
    /// </list>
    /// </summary>
    public sealed class UndoGroups
    {
        /// <summary>Số thao tác nhớ tối đa (cũ hơn → quên, lùi tới đó như AutoCAD thường).</summary>
        public const int Capacity = 200;

        /// <summary>Bản ghi đếm trong bản vẽ: lệnh tool tự chạy nào cũng tăng số này, để bước UNDO của nó không bao giờ rỗng (bước rỗng → <see cref="Undo"/> không dám lùi thêm).</summary>
        public const string StepKey = "TPA_SYNC_STEP";

        private readonly List<Group> _done = new List<Group>();
        private readonly List<Group> _undone = new List<Group>();
        private int _chainedUndo;
        private bool _chainedRedo;

        /// <summary>Số thao tác đang nhớ (để test).</summary>
        public int Count => _done.Count;

        /// <summary>
        /// Một lệnh có bước UNDO vừa xong; <paramref name="changed"/> = lệnh có sửa đối tượng. <paramref name="followUp"/> = lệnh tool tự chạy sau
        /// thao tác vừa rồi → gộp vào thao tác đó. Lệnh mới làm mất phần làm lại được (như AutoCAD).
        /// </summary>
        public void Step(bool followUp, bool changed)
        {
            ClearChain(); // lệnh U / MREDO sổ gửi luôn chạy trước lệnh mới — còn đếm là đã mất
            _undone.Clear();
            Group? last = _done.LastOrDefault();
            if (followUp && last != null && !last.View)
            {
                last.Changed.Add(changed);
                return;
            }

            Push(new Group(changed, false));
        }

        /// <summary>Khung nhìn đổi ngoài lệnh (cuộn chuột, pan) — một bước; nhiều lần liền nhau AutoCAD gộp một.</summary>
        public void View()
        {
            Group? last = _done.LastOrDefault();
            if (last != null && last.View)
            {
                return;
            }

            ClearChain();
            _undone.Clear();
            Push(new Group(false, true));
        }

        /// <summary>
        /// U vừa lùi một bước (<paramref name="changed"/> = có sửa đối tượng) → trả số lệnh U cần gửi thêm (0 = đủ). U do sổ gửi thì chỉ đếm.
        /// </summary>
        public int Undo(bool changed)
        {
            if (_chainedUndo > 0)
            {
                _chainedUndo--;
                return 0;
            }

            if (_done.Count == 0)
            {
                _undone.Add(new Group(changed, false)); // bước không có trong sổ — làm lại cũng một bước
                return 0;
            }

            Group group = _done[_done.Count - 1];
            if (group.Changed[group.Changed.Count - 1] != changed || (!changed && group.Changed.Count > 1))
            {
                // U vừa lùi không phải bước sổ chờ — hoặc lùi một bước không sửa gì (có thể là lần cuộn chuột về đúng chỗ cũ, sổ không thấy):
                // không chắc → không lùi thêm.
                Forget();
                return 0;
            }

            _done.RemoveAt(_done.Count - 1);
            _undone.Add(group);
            _chainedUndo = group.Changed.Count - 1;
            return _chainedUndo;
        }

        /// <summary>
        /// REDO / MREDO vừa làm lại <paramref name="steps"/> bước (Ctrl+Y = 1; 0 = không biết) — <paramref name="changed"/> = có sửa đối tượng
        /// ("Nothing to redo" = không) → trả số bước cần MREDO thêm (một lệnh MREDO n). MREDO do sổ gửi thì bỏ qua.
        /// </summary>
        public int Redo(bool changed, int steps)
        {
            if (_chainedRedo)
            {
                _chainedRedo = false;
                return 0;
            }

            if (steps != 1 || _undone.Count == 0 || _undone[_undone.Count - 1].Changed[0] != changed)
            {
                Forget(); // không biết bước nào vừa làm lại / không làm lại được gì
                return 0;
            }

            Group group = _undone[_undone.Count - 1];
            _undone.RemoveAt(_undone.Count - 1);
            _done.Add(group);
            _chainedRedo = group.Changed.Count > 1;
            return group.Changed.Count - 1;
        }

        /// <summary>Không còn chắc sổ khớp ngăn UNDO của AutoCAD → quên hết (lệnh U / MREDO đã gửi vẫn được nhận ra).</summary>
        public void Forget()
        {
            _done.Clear();
            _undone.Clear();
        }

        /// <summary>Lệnh U / MREDO sổ đã gửi không chạy được (lỗi gửi) → không chờ nữa.</summary>
        public void ClearChain()
        {
            _chainedUndo = 0;
            _chainedRedo = false;
        }

        private void Push(Group group)
        {
            _done.Add(group);
            if (_done.Count > Capacity)
            {
                _done.RemoveAt(0);
            }
        }

        /// <summary>Một thao tác: các bước AutoCAD theo thứ tự làm, mỗi bước có sửa đối tượng hay không.</summary>
        private sealed class Group
        {
            public Group(bool changed, bool view)
            {
                Changed = new List<bool> { changed };
                View = view;
            }

            public List<bool> Changed { get; }

            public bool View { get; }
        }
    }
}
