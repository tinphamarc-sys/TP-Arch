using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Mặt nhìn của món đồ.</summary>
    public enum FurnitureView
    {
        /// <summary>Mặt bằng: x ∈ [−B/2, B/2], y = 0 áp tường, +y vào phòng.</summary>
        Plan,

        /// <summary>Mặt đứng nhìn từ trong phòng: x ∈ [−B/2, B/2], y = 0 là ĐÁY món (chưa cộng cách sàn).</summary>
        Front,

        /// <summary>Mặt bên: x = 0 là lưng (tường), x = S là mặt trước; y = 0 là đáy món.</summary>
        Side,
    }

    /// <summary>
    /// Hình ba mặt của đồ dựng sẵn (spec furniture-free-place, phần 2a). Hình tham số theo rộng × sâu × cao; chi tiết nhỏ kẹp theo cỡ món nên đổi cỡ không văng ra ngoài. Mặt bằng của các
    /// món cũ vẫn ở <see cref="FurnitureRules.Shape"/>. Thuần — test <c>FurnitureFiguresTests</c>.
    /// </summary>
    public static class FurnitureFigures
    {
        public static FurnitureShape Of(string? kind, FurnitureView view, double width, double depth, double height)
        {
            string k = kind ?? string.Empty;
            double w = Math.Max(width, 1), d = Math.Max(depth, 1), z = Math.Max(height, 1);
            return view == FurnitureView.Plan ? FurnitureRules.Shape(k, w, d) : view == FurnitureView.Front ? Front(k, w, d, z) : Side(k, w, d, z);
        }

        /// <summary>Mặt bằng của món thêm ở phần 2a; khóa lạ → khung + chéo.</summary>
        internal static void Plan(FurnitureShape s, string kind, double w, double d)
        {
            double h = w / 2;
            switch (kind)
            {
                case "toilet2":
                    Toilet(s, h, d, Math.Min(200, d * 0.28));
                    s.Line(-h * 0.35, d * 0.08, h * 0.35, d * 0.08);
                    break;

                case "toiletwall":
                    s.Path(false, (-h, d * 0.5), (-h, 0), (h, 0), (h, d * 0.5));
                    s.Arc(0, d * 0.5, h, d * 0.5, 0, 180);
                    s.Ellipse(0, d * 0.52, h * 0.68, d * 0.36);
                    break;

                case "squat":
                    s.Rect(-h, 0, h, d);
                    s.Ellipse(0, d * 0.5, h * 0.42, d * 0.36);
                    s.Rect(-h * 0.88, d * 0.3, -h * 0.52, d * 0.72);
                    s.Rect(h * 0.52, d * 0.3, h * 0.88, d * 0.72);
                    s.Circle(0, d * 0.28, Math.Min(h, d) * 0.12);
                    break;

                case "urinal":
                    s.Path(false, (-h, d * 0.38), (-h, 0), (h, 0), (h, d * 0.38));
                    s.Arc(0, d * 0.38, h, d * 0.62, 0, 180);
                    s.Ellipse(0, d * 0.45, h * 0.65, d * 0.35);
                    break;

                case "basintop":
                    s.Rect(-h, 0, h, d);
                    Bowl(s, 0, d, Math.Min(230, w * 0.4));
                    break;

                case "vanity":
                    s.Rect(-h, 0, h, d);
                    Bowl(s, 0, d, Math.Min(240, w * 0.4));
                    break;

                case "vanity2":
                    s.Rect(-h, 0, h, d);
                    Bowl(s, -h / 2, d, Math.Min(230, w * 0.2));
                    Bowl(s, h / 2, d, Math.Min(230, w * 0.2));
                    break;

                case "showerrect":
                {
                    double t = Math.Min(25, Math.Min(w, d) * 0.1);
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, d - t, h, d - t);
                    s.Line(h - t, 0, h - t, d - t);
                    s.Line(-h, 0, h - t, d - t);
                    s.Line(h - t, 0, -h, d - t);
                    s.Circle(0, d / 2, Math.Min(50, Math.Min(w, d) * 0.1));
                    break;
                }

                case "glass":
                case "ledge":
                    s.Rect(-h, 0, h, d);
                    break;

                case "mirror":
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, d * 0.6, h, d * 0.6);
                    break;

                case "mirrorbox":
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, d * 0.85, h, d * 0.85);
                    s.Line(0, d * 0.85, 0, d);
                    break;

                case "showerset":
                {
                    double bar = Math.Min(60, w * 0.2), foot = Math.Min(50, d * 0.15), r = Math.Min(h, d * 0.35);
                    s.Rect(-bar, 0, bar, foot);
                    s.Line(0, foot, 0, d - (2 * r));
                    s.Circle(0, d - r, r);
                    s.Line(-h, foot, -h, d * 0.2); // giữ đúng bề rộng khai báo
                    s.Line(h, foot, h, d * 0.2);
                    s.Line(-h, foot, h, foot);
                    break;
                }

                case "tubcorner":
                {
                    // Cung lõm ra phòng: hai cạnh áp tường, góc trước vát tròn.
                    double e = Math.Min(80, Math.Min(w, d) * 0.08), a = w * 0.45, b = d * 0.45;
                    s.Path(true, (-h, 0), (h, 0), (h, d * 0.45), (h - (w * 0.55), d), (-h, d));
                    s.Ellipse(-h + (w * 0.42), d * 0.42, a - (w * 0.1) - e, b - (d * 0.1) - e);
                    s.Circle(-h + (w * 0.2), d * 0.2, Math.Min(30, w * 0.03));
                    break;
                }

                case "paper":
                    s.Rect(-h, 0, h, d * 0.2);
                    s.Rect(-h * 0.8, d * 0.2, h * 0.8, d);
                    break;

                case "towel":
                    s.Line(-h, 0, -h, d);
                    s.Line(h, 0, h, d);
                    s.Line(-h, d, h, d);
                    s.Line(-h, d * 0.6, h, d * 0.6);
                    break;

                case "bidet":
                    s.Rect(-h, 0, h, d * 0.4);
                    s.Rect(-h * 0.4, d * 0.4, h * 0.4, d);
                    break;

                case "drain":
                    s.Rect(-h, 0, h, d);
                    s.Circle(0, d / 2, Math.Min(h, d / 2) * 0.75);
                    s.Line(-h, 0, h, d);
                    s.Line(h, 0, -h, d);
                    break;

                case "heater":
                    s.Rect(-h, 0, h, d);
                    s.Circle(0, d / 2, Math.Min(h, d / 2) * 0.35);
                    break;

                case "dryer":
                    s.Rect(-h, 0, h, d);
                    s.Circle(0, d / 2, Math.Min(w, d) * 0.35);
                    s.Circle(0, d / 2, Math.Min(w, d) * 0.12);
                    break;

                case "stall":
                {
                    // Hai vách bên + mặt trước có cửa mở vào trong.
                    double t = Math.Min(18, w * 0.04), side = Math.Min(150, w * 0.15), door = w - (2 * side);
                    s.Rect(-h, 0, -h + t, d);
                    s.Rect(h - t, 0, h, d);
                    s.Rect(-h + t, d - t, -h + side, d);
                    s.Rect(h - side, d - t, h - t, d);
                    if (door < d)
                    {
                        s.Line(-h + side, d - t, -h + side, d - t - door);
                        s.Arc(-h + side, d - t, door, door, 270, 360);
                    }

                    break;
                }

                case "kitchenup":
                {
                    // Tủ treo phía trên mặt cắt ngang: khung + gạch chéo như quy ước tủ trên.
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, 0, h, d);
                    s.Line(-h, d, h, 0);
                    break;
                }

                case "bookcase":
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, d - Math.Min(20, d * 0.1), h, d - Math.Min(20, d * 0.1));
                    foreach (double x in Splits(w, 450))
                    {
                        s.Line(x - h, 0, x - h, d);
                    }

                    break;

                default:
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, 0, h, d);
                    break;
            }
        }

        /// <summary>Két nước + thân bầu dục + vành ngồi.</summary>
        internal static void Toilet(FurnitureShape s, double h, double d, double tank)
        {
            s.Rect(-h, 0, h, tank);
            s.Ellipse(0, tank + ((d - tank) / 2), h * 0.92, (d - tank) / 2);
            s.Ellipse(0, tank + ((d - tank) * 0.54), h * 0.64, (d - tank) * 0.36);
        }

        private static void Bowl(FurnitureShape s, double x, double d, double rx)
        {
            s.Ellipse(x, d * 0.55, rx, d * 0.33);
            s.Circle(x, d * 0.12, Math.Min(18, d * 0.05));
        }

        private static FurnitureShape Front(string kind, double w, double d, double z)
        {
            var s = new FurnitureShape();
            double h = w / 2;
            switch (kind)
            {
                case "bed2":
                case "bed1":
                {
                    s.Rect(-h, 0, h, z);
                    s.Rect(-h, z * 0.14, h, z * 0.5);
                    int n = kind == "bed2" ? 2 : 1;
                    double gap = w * 0.05, one = (w - (gap * (n + 1))) / n;
                    for (int i = 0; i < n; i++)
                    {
                        double x = -h + gap + (i * (one + gap));
                        s.Rect(x, z * 0.5, x + one, z * 0.68);
                    }

                    break;
                }

                case "nightstand":
                    s.Rect(-h, 0, h, z);
                    s.Line(-h, z / 2, h, z / 2);
                    Handle(s, 0, z * 0.75, w * 0.12);
                    Handle(s, 0, z * 0.25, w * 0.12);
                    break;

                case "wardrobe":
                case "mirrorbox":
                case "kitchenup":
                case "tv":
                    Doors(s, h, 0, z, kind == "mirrorbox" ? 2 : Math.Max(1, (int)Math.Round(w / 600)));
                    break;

                case "kitchen":
                {
                    double plinth = z * 0.12, top = z * 0.95;
                    s.Rect(-h, plinth, h, top);
                    s.Rect(-h, top, h, z);
                    s.Rect(-h + (w * 0.01), 0, h - (w * 0.01), plinth);
                    foreach (double x in Splits(w, 600))
                    {
                        s.Line(x - h, plinth, x - h, top);
                    }

                    break;
                }

                case "sofa3":
                {
                    double arm = Math.Min(200, w * 0.1), leg = z * 0.09;
                    s.Rect(-h, leg, -h + arm, z * 0.7);
                    s.Rect(h - arm, leg, h, z * 0.7);
                    s.Rect(-h + arm, leg, h - arm, z * 0.5);
                    s.Rect(-h + arm, z * 0.5, h - arm, z);
                    double seat = (w - (2 * arm)) / 3;
                    for (int i = 1; i < 3; i++)
                    {
                        s.Line(-h + arm + (i * seat), leg, -h + arm + (i * seat), z);
                    }

                    foreach (int side in new[] { -1, 1 })
                    {
                        s.Line(side * (h - (arm / 2)), 0, side * (h - (arm / 2)), leg);
                    }

                    break;
                }

                case "coffee":
                case "dining6":
                case "desk":
                    Table(s, -h, h, z);
                    break;

                case "bookcase":
                    s.Rect(-h, 0, h, z);
                    foreach (double y in Splits(z, 350))
                    {
                        s.Line(-h, y, h, y);
                    }

                    foreach (double x in Splits(w, 450))
                    {
                        s.Line(x - h, 0, x - h, z);
                    }

                    break;

                case "fridge":
                    s.Rect(-h, 0, h, z);
                    s.Line(-h, z * 0.4, h, z * 0.4);
                    s.Line(-h * 0.8, z * 0.45, -h * 0.8, z * 0.65);
                    s.Line(-h * 0.8, z * 0.2, -h * 0.8, z * 0.35);
                    break;

                case "toilet":
                    s.Rect(-h, z * 0.52, h, z);
                    s.Path(true, (-h * 0.92, z * 0.52), (h * 0.92, z * 0.52), (h * 0.62, 0), (-h * 0.62, 0));
                    s.Line(-h * 0.88, z * 0.47, h * 0.88, z * 0.47);
                    break;

                case "toilet2":
                    s.Rect(-h, z * 0.54, h, z * 0.96);
                    s.Rect(-h * 1.0, z * 0.96, h * 1.0, z);
                    s.Path(true, (-h * 0.92, z * 0.52), (h * 0.92, z * 0.52), (h * 0.55, 0), (-h * 0.55, 0));
                    s.Line(-h * 0.88, z * 0.47, h * 0.88, z * 0.47);
                    break;

                case "toiletwall":
                    s.Path(true, (-h, z), (h, z), (h * 0.75, z * 0.3), (h * 0.35, 0), (-h * 0.35, 0), (-h * 0.75, z * 0.3));
                    s.Line(-h * 0.97, z * 0.89, h * 0.97, z * 0.89);
                    break;

                case "squat":
                    s.Rect(-h, 0, h, z);
                    s.Line(-h, z * 0.85, h, z * 0.85);
                    break;

                case "urinal":
                    s.Path(true, (-h, z), (h, z), (h, z * 0.2), (h * 0.5, 0), (-h * 0.5, 0), (-h, z * 0.2));
                    s.Ellipse(0, z * 0.45, h * 0.66, z * 0.32);
                    break;

                case "basin":
                    s.Path(true, (-h, z), (h, z), (h * 0.68, 0), (-h * 0.68, 0));
                    s.Line(-h, z * 0.8, h, z * 0.8);
                    break;

                case "basintop":
                    s.Rect(-h, z * 0.78, h, z * 0.84);
                    s.Path(true, (-w * 0.23, z), (w * 0.23, z), (w * 0.17, z * 0.84), (-w * 0.17, z * 0.84));
                    s.Line(-h * 0.92, 0, -h * 0.92, z * 0.78);
                    s.Line(h * 0.92, 0, h * 0.92, z * 0.78);
                    s.Line(-h, 0, h, 0);
                    break;

                case "vanity":
                case "vanity2":
                {
                    double low = z * 0.12, top = z * 0.93;
                    s.Rect(-h, low, h, top);
                    s.Rect(-h, top, h, z);
                    int n = kind == "vanity" ? 2 : 4;
                    for (int i = 1; i < n; i++)
                    {
                        s.Line(-h + (i * w / n), low, -h + (i * w / n), top);
                    }

                    s.Line(-h * 0.9, 0, -h * 0.9, low);
                    s.Line(h * 0.9, 0, h * 0.9, low);
                    break;
                }

                case "shower":
                case "showerrect":
                {
                    double t = Math.Min(25, w * 0.05);
                    s.Rect(-h, 0, h, z);
                    s.Rect(-h + t, t, h - t, z - t);
                    s.Line(w * 0.12, t, w * 0.12, z - t);
                    s.Line(w * 0.18, z * 0.45, w * 0.18, z * 0.6);
                    break;
                }

                case "glass":
                    s.Rect(-h, 0, h, z);
                    Shine(s, h, z);
                    break;

                case "mirror":
                    s.Rect(-h, 0, h, z);
                    Shine(s, h, z);
                    break;

                case "showerset":
                    s.Line(0, 0, 0, z);
                    s.Rect(-h, z * 0.18, h, z * 0.23);
                    s.Rect(-h * 0.8, z * 0.96, h * 0.8, z);
                    s.Rect(-h * 0.2, z * 0.6, h * 0.2, z * 0.72);
                    break;

                case "tub":
                case "tubcorner":
                    s.Rect(-h, 0, h, z);
                    s.Line(-h, z * 0.9, h, z * 0.9);
                    break;

                case "towel":
                    s.Rect(-h, z * 0.6, h, z);
                    s.Line(-h, 0, -h, z);
                    s.Line(h, 0, h, z);
                    s.Line(-h, 0, h, 0);
                    break;

                case "paper":
                    s.Rect(-h, 0, h, z);
                    s.Circle(0, z * 0.45, Math.Min(h, z / 2) * 0.7);
                    break;

                case "bidet":
                    s.Rect(-h * 0.5, z * 0.55, h * 0.5, z);
                    s.Line(0, z * 0.55, 0, 0);
                    s.Rect(-h, z * 0.35, h, z * 0.5);
                    break;

                case "heater":
                    s.Rect(-h, 0, h, z);
                    s.Circle(0, z * 0.3, Math.Min(h, z) * 0.12);
                    s.Line(-w * 0.2, z * 0.12, w * 0.2, z * 0.12);
                    break;

                case "washer":
                case "dryer":
                    s.Rect(-h, 0, h, z);
                    s.Circle(0, z * 0.45, Math.Min(w, z) * 0.33);
                    s.Line(-h, z * 0.86, h, z * 0.86);
                    if (kind == "dryer")
                    {
                        s.Circle(0, z * 0.45, Math.Min(w, z) * 0.12);
                    }

                    break;

                case "stall":
                {
                    double side = Math.Min(150, w * 0.15);
                    s.Rect(-h, 0, h, z);
                    s.Line(-h + side, 0, -h + side, z);
                    s.Line(h - side, 0, h - side, z);
                    s.Circle(h - (side * 1.5), z * 0.48, Math.Min(25, w * 0.03));
                    break;
                }

                case "plant":
                    Plant(s, 0, h, z);
                    break;

                default:
                    s.Rect(-h, 0, h, z);
                    break;
            }

            return s;
        }

        private static FurnitureShape Side(string kind, double w, double d, double z)
        {
            var s = new FurnitureShape();
            switch (kind)
            {
                case "bed2":
                case "bed1":
                    s.Rect(0, 0, d * 0.04, z);
                    s.Rect(d * 0.04, z * 0.14, d, z * 0.5);
                    s.Rect(d * 0.06, z * 0.5, d * 0.26, z * 0.64);
                    s.Line(d * 0.97, 0, d * 0.97, z * 0.14);
                    break;

                case "sofa3":
                    s.Path(true, (0, z * 0.09), (0, z), (d * 0.2, z), (d * 0.27, z * 0.7), (d, z * 0.7), (d, z * 0.09));
                    s.Line(d * 0.1, 0, d * 0.1, z * 0.09);
                    s.Line(d * 0.9, 0, d * 0.9, z * 0.09);
                    break;

                case "coffee":
                case "dining6":
                case "desk":
                    Table(s, 0, d, z);
                    break;

                case "kitchen":
                    s.Rect(0, z * 0.12, d * 0.96, z * 0.95);
                    s.Rect(0, z * 0.95, d, z);
                    s.Rect(0, 0, d * 0.88, z * 0.12);
                    break;

                case "toilet":
                case "toilet2":
                {
                    double tank = d * 0.28, seat = z * 0.52;
                    s.Rect(0, seat, tank, z);
                    if (kind == "toilet2")
                    {
                        s.Line(0, z * 0.96, tank, z * 0.96);
                    }

                    s.Path(true, (d * 0.1, 0), (d * 0.1, seat), (d, seat), (d * 0.96, z * 0.42), (d * 0.68, z * 0.2), (d * 0.62, 0));
                    s.Line(tank, z * 0.47, d * 0.98, z * 0.47);
                    break;
                }

                case "toiletwall":
                    s.Path(true, (0, 0), (0, z), (d, z), (d * 0.9, z * 0.65), (d * 0.22, 0));
                    s.Line(0, z * 0.89, d * 0.97, z * 0.89);
                    break;

                case "urinal":
                    s.Path(true, (0, 0), (0, z), (d * 0.45, z), (d, z * 0.36), (d * 0.8, z * 0.12));
                    break;

                case "basin":
                    s.Path(true, (0, 0), (0, z), (d, z), (d * 0.78, z * 0.1));
                    break;

                case "basintop":
                    s.Rect(0, z * 0.78, d, z * 0.84);
                    s.Path(true, (d * 0.2, z), (d * 0.88, z), (d * 0.78, z * 0.84), (d * 0.3, z * 0.84));
                    s.Line(d * 0.92, 0, d * 0.92, z * 0.78);
                    s.Line(0, 0, d, 0);
                    s.Line(d * 0.08, 0, d * 0.08, z * 0.78);
                    break;

                case "vanity":
                case "vanity2":
                    s.Rect(0, z * 0.12, d * 0.96, z * 0.93);
                    s.Rect(0, z * 0.93, d, z);
                    s.Line(d * 0.1, 0, d * 0.1, z * 0.12);
                    s.Line(d * 0.86, 0, d * 0.86, z * 0.12);
                    break;

                case "shower":
                case "showerrect":
                {
                    double t = Math.Min(25, d * 0.05);
                    s.Rect(0, 0, d, z);
                    s.Rect(t, t, d - t, z - t);
                    break;
                }

                case "showerset":
                    s.Line(d * 0.08, 0, d * 0.08, z);
                    s.Line(0, z * 0.2, d * 0.25, z * 0.2);
                    s.Line(0, z, d * 0.7, z);
                    s.Rect(d * 0.4, z * 0.96, d, z * 0.98);
                    s.Line(d * 0.7, z * 0.98, d * 0.7, z);
                    s.Line(0, 0, d * 0.08, 0);
                    break;

                case "towel":
                    s.Path(true, (0, z * 0.6), (0, z), (d, z), (d, z * 0.6));
                    s.Line(d, z * 0.6, d, 0);
                    break;

                case "paper":
                    s.Line(0, 0, 0, z);
                    s.Line(0, z, d, z);
                    s.Circle(d * 0.6, z * 0.4, Math.Min(d * 0.4, z * 0.4));
                    break;

                case "bidet":
                    s.Rect(0, z * 0.35, d * 0.4, z * 0.5);
                    s.Path(true, (d * 0.3, z * 0.55), (d, z * 0.9), (d, z), (d * 0.3, z * 0.7));
                    s.Line(d * 0.4, z * 0.55, d * 0.4, 0);
                    break;

                case "plant":
                    Plant(s, d / 2, d / 2, z);
                    break;

                default:
                    s.Rect(0, 0, d, z); // tủ, máy giặt, gương… nhìn bên hông là một khối
                    break;
            }

            return s;
        }

        private static void Doors(FurnitureShape s, double h, double y0, double y1, int count)
        {
            s.Rect(-h, y0, h, y1);
            for (int i = 1; i < count; i++)
            {
                double x = -h + (i * 2 * h / count);
                s.Line(x, y0, x, y1);
            }
        }

        private static void Table(FurnitureShape s, double x0, double x1, double z)
        {
            double top = Math.Min(40, z * 0.1), leg = Math.Min(50, (x1 - x0) * 0.08), inset = leg * 0.6;
            s.Rect(x0, z - top, x1, z);
            s.Rect(x0 + inset, 0, x0 + inset + leg, z - top);
            s.Rect(x1 - inset - leg, 0, x1 - inset, z - top);
        }

        private static void Handle(FurnitureShape s, double x, double y, double half) => s.Line(x - half, y, x + half, y);

        private static void Shine(FurnitureShape s, double h, double z)
        {
            double run = Math.Min(h, z) * 0.5;
            s.Line(-h * 0.7, z * 0.55, (-h * 0.7) + run, (z * 0.55) + (run * 0.8));
            s.Line(-h * 0.45, z * 0.5, (-h * 0.45) + run, (z * 0.5) + (run * 0.8));
        }

        private static void Plant(FurnitureShape s, double x, double r, double z)
        {
            s.Path(true, (x - (r * 0.45), 0), (x + (r * 0.45), 0), (x + (r * 0.55), z * 0.24), (x - (r * 0.55), z * 0.24));
            s.Ellipse(x, z * 0.62, r, z * 0.38);
            s.Line(x, z * 0.24, x, z * 0.7);
        }

        /// <summary>Các vạch chia đều bên trong [0, length], mỗi khoang gần <paramref name="module"/>.</summary>
        private static IEnumerable<double> Splits(double length, double module)
        {
            int n = Math.Max(1, (int)Math.Round(length / module));
            return Enumerable.Range(1, n - 1).Select(i => i * length / n);
        }
    }
}
