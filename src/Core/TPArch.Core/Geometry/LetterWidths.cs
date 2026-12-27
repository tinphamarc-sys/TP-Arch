using System.Linq;
using System.Text;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Bề rộng chữ ước theo phông Arial, cho khung và nét gạch chân phải trùm hết chữ. Ước đều mỗi chữ một bề rộng thì tên dài toàn chữ hoa ("MẶT BẰNG TẦNG 1", "TUONG NGAN") lòi ra
    /// ngoài (robot 26/12).
    /// </summary>
    public static class LetterWidths
    {
        /// <param name="height">Chiều cao chữ hoa (cao chữ của AutoCAD).</param>
        public static double Of(string? text, double height) => (text ?? string.Empty).Sum(Advance) * height;

        /// <summary>Bề rộng một chữ so với chiều cao chữ hoa; chữ có dấu = chữ không dấu.</summary>
        private static double Advance(char letter)
        {
            char c = letter == 'Đ' ? 'D' : char.IsSurrogate(letter) ? 'O' : letter.ToString().Normalize(NormalizationForm.FormD)[0];
            switch (c)
            {
                case 'M':
                case 'W':
                    return 1.32;
                case '%':
                    return 1.25;
                case 'm':
                    return 1.17;
                case 'w':
                    return 1.02;
                case 'C':
                case 'D':
                case 'G':
                case 'H':
                case 'N':
                case 'O':
                case 'Q':
                case 'R':
                case 'U':
                    return 1.09;
                case '+':
                case '=':
                case '±':
                case '×':
                    return 0.82;
                case '(':
                case ')':
                case '-':
                case '²':
                case '³':
                    return 0.47;
                case 'I':
                    return 0.39;
                default:
                    return c >= 'A' && c <= 'Z' ? 0.94 : char.IsLetterOrDigit(c) ? 0.78 : 0.4;
            }
        }
    }
}
