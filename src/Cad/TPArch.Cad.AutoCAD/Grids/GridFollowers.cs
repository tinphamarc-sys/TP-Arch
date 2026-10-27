using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Grids;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>Số cấu kiện một loại sẽ đi theo lưới (G6): dời / bỏ gắn.</summary>
    public sealed class GridFollowCount
    {
        public GridFollowCount(string label, int move, int detach)
        {
            Label = label ?? string.Empty;
            Move = move;
            Detach = detach;
        }

        /// <summary>Tên loại, vd. "cột", "dầm", "tường".</summary>
        public string Label { get; }

        public int Move { get; }

        public int Detach { get; }
    }

    /// <summary>
    /// Bộ "đi theo lưới" của MỘT module (G6, spec grid-v2): module vẽ cấu kiện cài và đăng ký ở <c>Initialize</c> (<see cref="GridFollowers.Register"/>);
    /// module Công trình gọi khi lưu lưới chung — trong CÙNG lệnh → một bước UNDO cho lưới + cấu kiện. Logic dời ở Core <see cref="GridFollow"/>.
    /// </summary>
    public interface IGridFollower
    {
        /// <summary>Đếm cấu kiện sẽ dời / bỏ gắn (chạy trên bản sao — không sửa bản vẽ).</summary>
        IReadOnlyList<GridFollowCount> Count(Transaction tr, Database db, GridFollowContext context);

        /// <summary>Dời + vẽ lại cấu kiện (tự mở giao dịch, trong lệnh đang chạy). Cảnh báo (bỏ gắn, không dời được) ghi vào <paramref name="warnings"/>.</summary>
        IReadOnlyList<GridFollowCount> Apply(Document doc, GridFollowContext context, ICollection<string> warnings);
    }

    /// <summary>Danh bạ bộ đi theo lưới (tĩnh — module nạp trong cùng tiến trình AutoCAD). Thứ tự gọi = thứ tự đăng ký.</summary>
    public static class GridFollowers
    {
        private static readonly List<IGridFollower> Registered = new List<IGridFollower>();

        public static void Register(IGridFollower follower)
        {
            if (follower is null)
            {
                throw new ArgumentNullException(nameof(follower));
            }

            lock (Registered)
            {
                Registered.RemoveAll(f => f.GetType() == follower.GetType());
                Registered.Add(follower);
            }
        }

        public static IReadOnlyList<IGridFollower> All
        {
            get
            {
                lock (Registered)
                {
                    return Registered.ToList();
                }
            }
        }

        /// <summary>"12 cột, 8 dầm, 6 tường (2 bỏ gắn)"; không có gì → rỗng (<see cref="GridFollow.Summary"/>).</summary>
        public static string Summary(IEnumerable<GridFollowCount> counts) =>
            GridFollow.Summary((counts ?? Enumerable.Empty<GridFollowCount>()).Select(c => (c.Label, c.Move, c.Detach)));
    }
}
