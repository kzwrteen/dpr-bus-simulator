using UnityEngine;

namespace DprBus
{
    public sealed partial class BusGame
    {
        private GUIStyle normalStyle, headingStyle, largeStyle, dimStyle;
        private static readonly Color Ink = new Color(0.91f, 0.94f, 0.89f);
        private static readonly Color Soft = new Color(0.65f, 0.73f, 0.70f);
        private static readonly Color Glow = new Color(0.97f, 0.77f, 0.41f);
        private static readonly Color Mint = new Color(0.66f, 0.89f, 0.75f);
        private static readonly Color Pane = new Color(0.055f, 0.080f, 0.082f, 0.93f);
        private static readonly Color Edge = new Color(0.22f, 0.32f, 0.31f);

        private void OnGUI()
        {
            if (smoke || bus == null) return;
            if (normalStyle == null)
            {
                normalStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, clipping = TextClipping.Clip };
                headingStyle = new GUIStyle(normalStyle) { fontSize = 24, fontStyle = FontStyle.Bold };
                largeStyle = new GUIStyle(normalStyle) { fontSize = 57, fontStyle = FontStyle.Bold };
                dimStyle = new GUIStyle(normalStyle) { fontSize = 13 };
            }

            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));
            DrawRoute();
            DrawInstruments();
            if (map) DrawMap();
            if (help && !paused) DrawHelp(new Rect(416f, 206f, 448f, 270f));
            if (paused) DrawPause();
            GUI.matrix = old;
        }

        private string ServiceStatus()
        {
            if (!routeStarted) return "I: запустить двигатель  ·  Пробел: снять ручник";
            if (Stop == null) return "Смена завершена    " + totalBoarded + " вошли  /  " + totalAlighted + " вышли";
            if (!Stop.Aligned(bus)) return "Следуйте к зоне остановки по своей полосе";
            if (bus.Speed >= MaximumServiceSpeed) return "Полностью остановитесь в зоне";
            if (!bus.AnyDoorOpen) return "Откройте двери клавишей 1 или 2";
            if (alighting > 0) return "Высадка: " + alighting + " чел.  ·  ждут: " + waiting;
            if (waiting > 0) return "Посадка: " + waiting + " чел.  ·  в салоне: " + onboard;
            return "Остановка обслужена";
        }

        private void DrawRoute()
        {
            Panel(new Rect(22f, 20f, 480f, 148f));
            Tag(37f, 31f, 440f, "DPR BUS SIMULATOR   /   ПОЛИГОН", dimStyle, Mint);
            string title = Stop != null ? "01    " + Stop.Name + "    " + (stopIndex + 1) + "/" + BusTrainingWorld.Stops.Length : "01    Рейс завершён";
            Tag(36f, 51f, 447f, title, headingStyle, Ink);
            Tag(37f, 88f, 445f, ServiceStatus(), normalStyle, Glow);
            string time = Clock(elapsed);
            string timing = Stop == null ? "Штраф за время: " + totalLate + " сек." :
                "Цель " + Clock(Stop.Due) + "  +25 с   ·   " +
                (arrived ? "Прибытие " + Clock(displayedArrival) : "В пути " + time);
            if (Stop == null && recovered) timing += "   ·   использован возврат";
            else if (Stop == null) timing += "   ·   последний интервал " + SignedSeconds(StopTime);
            Tag(37f, 125f, 445f, timing, dimStyle, Soft);
        }

        private void DrawInstruments()
        {
            Panel(new Rect(22f, 541f, 483f, 153f));
            Tag(35f, 544f, 156f, Mathf.RoundToInt(bus.Speed).ToString("00"), largeStyle, Ink);
            Tag(116f, 564f, 64f, "км/ч", dimStyle, Soft);
            Tag(36f, 621f, 168f, Mathf.RoundToInt(bus.Rpm) + " об/мин", normalStyle, Soft);
            Tag(186f, 558f, 111f, bus.Reverse ? "R" : "D" + bus.Gear, headingStyle, bus.Reverse ? Glow : Mint);
            Tag(245f, 563f, 245f, bus.Engine ? (bus.Parking ? "РУЧНИК" : "ДВИГАТЕЛЬ ВКЛ") : "ДВИГАТЕЛЬ ВЫКЛ",
                normalStyle, bus.Parking || !bus.Engine ? Glow : Mint);

            string light = bus.Headlights ? "фары" : "—";
            string wipe = bus.Wipers ? "дворники" : "—";
            bool blink = Mathf.Repeat(Time.time, 0.86f) < 0.43f;
            string signal = !blink ? "" : bus.Signal == -1 ? "ЛЕВЫЙ" : bus.Signal == 1 ? "ПРАВЫЙ" : bus.Signal == 2 ? "АВАР." : "";
            string panel = "Двери " + (bus.DoorIsOpen(0) ? "1" : "×") + " / " + (bus.DoorIsOpen(1) ? "2" : "×") +
                "    ·    " + light + "    ·    " + wipe + "    " + signal;
            Tag(185f, 600f, 304f, panel, dimStyle, Glow);
            Tag(185f, 626f, 306f, "Салон: " + onboard + "   ·   C: " + (rig.Cab ? "кабина" : "снаружи"), dimStyle, Ink);
            DrawRect(new Rect(35f, 653f, 452f, 1f), Edge);
            Tag(37f, 659f, 450f, "WASD: движение    H: управление    Esc: пауза", dimStyle, Soft);
        }

        private void DrawMap()
        {
            const float ox = 992f, oy = 20f, ow = 266f;
            Panel(new Rect(ox, oy, ow, 217f));
            Tag(ox + 12f, oy + 9f, ow - 28f, "СХЕМА ПОЛИГОНА   /   НЕ КАРТА ГОРОДА", dimStyle, Soft);
            var view = new Rect(ox + 10f, oy + 40f, ow - 20f, 134f);
            DrawRect(view, new Color(0.09f, 0.13f, 0.13f));
            Vector2 ToMap(float x, float z)
                => new Vector2(view.center.x + Mathf.Clamp(x, -98f, 98f) * 1.08f,
                    view.center.y - Mathf.Clamp(z, -55f, 55f) * 1.08f);
            for (int i = 1; i < BusTrainingWorld.Map.Length; i++)
            {
                var a = BusTrainingWorld.Map[i - 1];
                var b = BusTrainingWorld.Map[i];
                Line(ToMap(a.x, a.y), ToMap(b.x, b.y), 6f, Edge);
            }
            for (int i = 0; i < BusTrainingWorld.Stops.Length; i++)
            {
                var location = BusTrainingWorld.Stops[i].Target;
                Vector2 mark = ToMap(location.x, location.z);
                DrawRect(new Rect(mark.x - 4f, mark.y - 4f, 8f, 8f), i == stopIndex ? Glow : i < stopIndex ? Mint : Soft);
            }
            Vector3 p = bus.transform.position, f = bus.transform.forward;
            Vector2 tip = ToMap(p.x, p.z), v = new Vector2(f.x, -f.z).normalized;
            Vector2 nose = tip + v * 8f;
            Vector2 tangent = new Vector2(-v.y, v.x) * 5f;
            Line(tip - v * 4f + tangent, nose, 2.8f, Ink);
            Line(tip - v * 4f - tangent, nose, 2.8f, Ink);
            Line(tip - v * 4f + tangent, tip - v * 4f - tangent, 1.8f, Ink);
            Tag(ox + 12f, oy + 182f, ow - 24f, Stop == null ? "Все остановки обслужены" :
                Stop.Name + "  /  по прямой " + Mathf.RoundToInt(Vector2.Distance(new Vector2(p.x, p.z),
                    new Vector2(Stop.Target.x, Stop.Target.z))) + " м", dimStyle, Glow);
        }

        private void DrawHelp(Rect panel)
        {
            Panel(panel);
            Tag(panel.x + 18f, panel.y + 13f, panel.width - 30f, "Управление", headingStyle, Ink);
            string[] entries = {
                "I пуск   ·   Пробел ручник   ·   R задний ход со стоянки",
                "W газ   ·   S тормоз   ·   A/D руль   ·   также стрелки",
                "1 / 2 передняя / задняя дверь   ·   F свет   ·   V щётки",
                "Q / E поворотники  ·  X аварийка  ·  T сумерки",
                "C смена камеры  ·  мышь обзор  ·  M схема  ·  H помощь",
                "Backspace: возврат к следующей остановке"
            };
            for (int i = 0; i < entries.Length; i++)
                Tag(panel.x + 18f, panel.y + 59f + i * 31f, panel.width - 36f, entries[i], dimStyle, Soft);
        }

        private void DrawPause()
        {
            DrawRect(new Rect(0f, 0f, 1280f, 720f), new Color(0f, 0f, 0f, 0.40f));
            DrawHelp(new Rect(416f, 194f, 448f, 273f));
            Panel(new Rect(416f, 475f, 448f, 62f));
            if (GUI.Button(new Rect(430f, 489f, 276f, 32f), "Продолжить (Esc)")) SetPaused(false);
            if (GUI.Button(new Rect(718f, 489f, 132f, 32f), "Выйти")) Application.Quit();
        }

        private static string Clock(float sec)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(sec));
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
        private static string SignedSeconds(int value) => (value > 0 ? "+" : "") + value + " с";
        private static void Panel(Rect r)
        {
            DrawRect(r, Pane);
            DrawRect(new Rect(r.x, r.y, r.width, 2f), Edge);
        }
        private static void DrawRect(Rect r, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
        private static void Tag(float x, float y, float w, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, style.fontSize + 12f), text, style);
        }
        private static void Line(Vector2 a, Vector2 b, float thickness, Color color)
        {
            Matrix4x4 old = GUI.matrix;
            Vector2 d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            DrawRect(new Rect(a.x, a.y - thickness * 0.5f, d.magnitude, thickness), color);
            GUI.matrix = old;
        }
    }
}
