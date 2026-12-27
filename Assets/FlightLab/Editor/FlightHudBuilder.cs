using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LowPolyAirCombat.Editor
{
    internal static class FlightHudBuilder
    {
        private static readonly Color Ink = new Color32(235, 246, 229, 255);
        private static readonly Color Muted = new Color32(188, 209, 188, 255);
        private static readonly Color Panel = new Color32(15, 30, 34, 211);
        private static readonly Color Mint = new Color32(197, 235, 158, 255);

        internal static FlightHud Create(FlightAircraft aircraft, FlightLabSession session, Material uiMaterial)
        {
            var canvasObject = new GameObject("HUD do FlightLab", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasObject.GetComponent<RectTransform>();
            var hud = canvasObject.AddComponent<FlightHud>();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var headingPanel = Box(root, "Rumo", new Vector2(0.5f, 0.94f), Vector2.zero, new Vector2(280f, 37f), Panel);
            var heading = Label(headingPanel, "Rumo", "345      000°      015", 18, Mint);
            var speed = Instrument(root, "Velocidade", new Vector2(0.12f, 0.58f));
            var height = Instrument(root, "Altura AGL", new Vector2(0.88f, 0.58f));

            var attitude = Rect(root, "Linha de atitude", new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(123f, 14f));
            Box(attitude, "Asa esquerda", new Vector2(0f, 0.5f), new Vector2(25f, 0f), new Vector2(45f, 2f), Mint);
            Box(attitude, "Asa direita", new Vector2(1f, 0.5f), new Vector2(-25f, 0f), new Vector2(45f, 2f), Mint);
            var diamond = Box(attitude, "Centro", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7f, 7f), Mint);
            diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var throttle = Label(Box(root, "Potência", Vector2.zero, new Vector2(115f, 69f),
                new Vector2(164f, 34f), Panel), "Potência", "Potência  0%", 16, Ink);
            var gear = Label(Box(root, "Trem", Vector2.zero, new Vector2(277f, 69f),
                new Vector2(148f, 34f), Panel), "Trem", "● Trem baixado", 16, Mint);
            var help = Box(root, "Atalhos", Vector2.zero, new Vector2(162f, 30f), new Vector2(258f, 26f), Panel);
            Label(help, "Atalhos", "R  Reiniciar     Esc  Pausar", 14, Ink);
            var notice = Label(Rect(root, "Aviso", new Vector2(0.5f, 0.19f), Vector2.zero, new Vector2(570f, 44f)),
                "Aviso", "", 21, Ink);
            notice.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);

            var pause = Rect(root, "Pausa", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Fill(pause);
            var scrim = pause.gameObject.AddComponent<Image>();
            scrim.color = new Color32(7, 15, 19, 175);
            var menu = Box(pause, "Painel de pausa", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(436f, 282f), new Color32(20, 36, 39, 255));
            Label(Rect(menu, "Título", new Vector2(0.5f, 0.84f), Vector2.zero, new Vector2(360f, 60f)), "Título", "Voo pausado", 29, Ink);
            Label(Rect(menu, "Controles", new Vector2(0.5f, 0.61f), Vector2.zero, new Vector2(385f, 70f)),
                "Teclas", "W/S  Nariz    A/D  Rolagem    Q/E  Direção\nShift/Ctrl  Potência    G  Trem    B  Freio", 16, Muted);
            var resume = Action(menu, "Retomar", 0.35f, Mint, new Color32(23, 35, 24, 255));
            var restart = Action(menu, "Reiniciar na pista", 0.15f, new Color32(46, 67, 66, 255), Ink);
            pause.gameObject.SetActive(false);

            foreach (var graphic in canvasObject.GetComponentsInChildren<Graphic>(true))
                graphic.material = uiMaterial;

            hud.Configure(aircraft, session, speed, height, heading, throttle, gear, notice, attitude,
                pause.gameObject, resume, restart);
            return hud;
        }

        private static Text Instrument(RectTransform root, string name, Vector2 anchor)
        {
            var panel = Box(root, name, anchor, Vector2.zero, new Vector2(145f, 65f), Panel);
            Box(panel, "Marca", new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(3f, 65f), Mint);
            Label(Rect(panel, "Unidade", new Vector2(0.5f, 0.76f), Vector2.zero, new Vector2(129f, 24f)),
                "Unidade", name, 14, Muted);
            return Label(Rect(panel, "Valor", new Vector2(0.5f, 0.32f), Vector2.zero, new Vector2(129f, 36f)),
                "Valor", "0", 28, Ink);
        }

        private static Button Action(RectTransform parent, string name, float y, Color background, Color ink)
        {
            var box = Box(parent, name, new Vector2(0.5f, y), Vector2.zero, new Vector2(340f, 44f), background);
            var image = box.GetComponent<Image>();
            image.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Label(box, "Rótulo", name, 17, ink);
            return button;
        }

        private static RectTransform Box(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Text Label(RectTransform parent, string name, string value, int size, Color color)
        {
            var rect = Rect(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Fill(rect);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = value;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }
    }
}
