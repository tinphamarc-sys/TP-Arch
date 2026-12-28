using System;

namespace TPArch.Core.Shortcuts
{
    /// <summary>
    /// Điểm AutoCAD vừa trả cho lệnh là số người dùng GÕ hay là chỗ con trỏ: số gõ giữ đúng tuyệt đối, chỉ điểm rê mới được nắn (AGENTS.md mục 37). Đếm ký tự đang gõ dở ở dòng
    /// lệnh, Enter là chốt. Sau Enter, AutoCAD còn nhận vài tin nhắn rồi mới đưa số cho lệnh: tay chạm chuột đúng lúc đó không được làm mất dấu (28/12: số gõ bị làm tròn như
    /// điểm rê). Thuần — test <c>TypedPointTests</c>.
    /// </summary>
    public sealed class TypedPoint
    {
        /// <summary>Chuột nhích trong chừng này mili giây sau Enter thì điểm vừa nhận vẫn là số vừa gõ.</summary>
        public const int Hold = 400;

        private int _characters;
        private int _entered;

        /// <summary>Đang gõ dở (chiều dài, góc, toạ độ, từ khóa).</summary>
        public bool IsTyping => _characters > 0;

        /// <summary>Điểm vừa nhận là số người dùng gõ rồi Enter.</summary>
        public bool IsTyped { get; private set; }

        /// <summary>Gõ thêm một ký tự.</summary>
        public void Add() => _characters++;

        /// <summary>Xóa lùi một ký tự.</summary>
        public void Remove() => _characters = Math.Max(0, _characters - 1);

        /// <summary>Enter hoặc Space.</summary>
        /// <param name="tick">Đồng hồ mili giây của máy (<see cref="Environment.TickCount"/>, có thể quay vòng).</param>
        public void Enter(int tick)
        {
            IsTyped = IsTyping;
            _characters = 0;
            _entered = tick;
        }

        /// <summary>Esc hoặc bấm chuột: lượt nhập mới.</summary>
        public void Clear()
        {
            IsTyped = false;
            _characters = 0;
        }

        /// <summary>Chuột vừa nhích: từ giờ là điểm rê, trừ khi số vừa gõ còn đang trên đường tới lệnh.</summary>
        public void Move(int tick)
        {
            if (unchecked(tick - _entered) > Hold)
            {
                IsTyped = false;
            }
        }
    }
}
