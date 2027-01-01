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
        private static readonly Color Mint = new Color32(190, 219, 179, 255);
        private static readonly Color Shell = new Color32(17, 29, 34, 255);
        private static readonly Color Amber = new Color32(237, 200, 130, 255);

        internal static FlightHud Create(FlightAircraft aircraft, FlightLabSession session, Material uiMaterial)
        {
            var root = CanvasRoot("HUD do FlightLab");
            var hud = root.gameObject.AddComponent<FlightHud>();
            AddEvents();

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
            var help = Box(root, "Atalhos", Vector2.zero, new Vector2(222f, 30f), new Vector2(378f, 26f), Panel);
            Label(help, "Atalhos", "M  Mapa     C  Câmera     R  Reiniciar     Esc  Pausar", 14, Ink);
            var notice = Label(Rect(root, "Aviso", new Vector2(0.5f, 0.19f), Vector2.zero, new Vector2(570f, 44f)),
                "Aviso", "", 21, Ink);
            notice.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            var simulation = Label(Box(root, "Modo de física", new Vector2(1f, 1f), new Vector2(-135f, -49f),
                new Vector2(210f, 27f), Panel), "Motor", "JSBSim", 15, Amber);
            simulation.transform.parent.gameObject.SetActive(false);

            var pause = Rect(root, "Pausa", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Fill(pause);
            var scrim = pause.gameObject.AddComponent<Image>();
            scrim.color = new Color32(7, 15, 19, 175);
            var menu = Box(pause, "Painel de pausa", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(480f, 352f), Shell);
            Label(Rect(menu, "Título", new Vector2(0.5f, 0.84f), Vector2.zero, new Vector2(360f, 60f)), "Título", "Voo pausado", 29, Ink);
            Label(Rect(menu, "Controles", new Vector2(0.5f, 0.63f), Vector2.zero, new Vector2(440f, 70f)),
                "Teclas", "W/S  Nariz    A/D  Rolagem    Q/E  Direção\nShift/Ctrl  Potência    G  Trem    B  Freio\nMouse direito  Orbitar    Rodinha  Zoom    M  Mapa\nV  Freio aerodinâmico    F7  Atmosfera", 15, Muted);
            var resume = Action(menu, "Retomar", 0.40f, Mint, new Color32(23, 35, 24, 255));
            var restart = Action(menu, "Reiniciar na pista", 0.25f, new Color32(46, 67, 66, 255), Ink);
            var mainMenu = Action(menu, "Menu principal", 0.10f, new Color32(46, 67, 66, 255), Ink);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(mainMenu.onClick, session.ReturnToMenu);
            pause.gameObject.SetActive(false);

            UseMaterial(root, uiMaterial);

            hud.Configure(aircraft, session, speed, height, heading, throttle, gear, notice, attitude,
                pause.gameObject, resume, restart, simulation);
            return hud;
        }

        internal static FlightMapOverlay CreateMap(FlightAircraft plane, string region, Texture2D texture, Material material)
        {
            var hud = Object.FindFirstObjectByType<FlightHud>();
            var root = hud.GetComponent<RectTransform>();
            var overlay = Box(root, "Sobreposição do mapa", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color32(6, 13, 18, 214));
            Fill(overlay);
            overlay.GetComponent<Image>().raycastTarget = true;
            var card = Box(overlay, "Mapa de navegação", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(514f, 608f), Shell);
            var title = Label(Rect(card, "Região", new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(460f, 45f)),
                "Região", region, 29, Ink);
            var chart = Picture(card, "Carta", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(455f, 455f), texture);
            Label(Rect(chart, "Norte", new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(32f, 26f)), "Norte", "N", 19, Ink);
            var marker = Rect(chart, "Aeronave", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            Label(marker, "Rumo da aeronave", "▲", 22, Amber).gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            var status = Label(Rect(card, "Estado", new Vector2(0.46f, 0f), new Vector2(0f, 42f), new Vector2(420f, 25f)),
                "Estado", "", 17, Ink);
            var legend = Label(Rect(card, "Legenda", new Vector2(0.5f, 0f), new Vector2(0f, 19f), new Vector2(420f, 23f)),
                "Legenda", "▲ Você     ━ Pista     M / Esc  Fechar", 15, Amber);
            var map = overlay.gameObject.AddComponent<FlightMapOverlay>();
            map.Configure(plane, marker, status, chart.GetComponent<RawImage>(), title, legend);
            overlay.gameObject.SetActive(false);
            UseMaterial(overlay, material);
            return map;
        }

        internal static void CreateMenu(Texture2D coast, Texture2D valley, Material material,
            FlightAircraftOption[] roster, Transform previewPoint)
        {
            var root = CanvasRoot("Menu principal");
            var navigation = root.gameObject.AddComponent<FlightLabNavigation>();
            var left = Box(root, "Sele??o de mapas", Vector2.zero, Vector2.zero, Vector2.zero,
                new Color32(10, 22, 27, 255));
            left.anchorMin = Vector2.zero;
            left.anchorMax = new Vector2(0f, 1f);
            left.pivot = new Vector2(0f, .5f);
            left.sizeDelta = new Vector2(500f, 0f);
            left.anchoredPosition = Vector2.zero;
            MenuLabel(left, "FlightLab", 43, Ink, 38f, -39f, 360f, 58f, FontStyle.Bold);
            MenuLabel(left, "Mapas", 24, Ink, 38f, -126f, 270f, 34f, FontStyle.Bold);
            var refresh = MenuButton(left, "Atualizar mapas", 328f, -123f, 134f, 34f);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(refresh.onClick, navigation.RefreshMaps);

            var viewport = Box(left, "Lista de mapas", Vector2.zero, Vector2.zero, Vector2.zero, Shell);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(37f, 112f);
            viewport.offsetMax = new Vector2(-37f, -164f);
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            var list = Rect(viewport, "Mapas dispon?veis", Vector2.up, Vector2.zero, Vector2.zero);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(.5f, 1f);
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 5f;
            layout.padding = new RectOffset(5, 5, 5, 5);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = list;

            var template = Box(root, "Modelo de item do mapa", Vector2.zero, Vector2.zero, new Vector2(410f, 86f),
                new Color32(32, 61, 63, 255));
            template.gameObject.AddComponent<LayoutElement>().preferredHeight = 86f;
            var row = Button(template);
            Picture(template, "Carta", new Vector2(0f, .5f), new Vector2(43f, 0f), new Vector2(64f, 64f), null);
            MenuLabel(template, "", 18, Ink, 87f, -7f, 307f, 45f, FontStyle.Bold);
            MenuLabel(template, "", 13, Muted, 87f, -51f, 307f, 24f);
            template.gameObject.SetActive(false);

            var exit = MenuButton(left, "Sair", 38f, -642f, 86f, 38f);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(exit.onClick, navigation.Quit);
            var status = MenuLabel(left, "", 14, Amber, 140f, -618f, 317f, 78f);
            status.alignment = TextAnchor.MiddleLeft;

            var right = Rect(root, "Hangar", new Vector2(1f, .5f), new Vector2(-390f, 0f), new Vector2(780f, 720f));
            right.anchorMin = new Vector2(1f, 0f);
            right.anchorMax = Vector2.one;
            right.sizeDelta = new Vector2(780f, 0f);
            right.anchoredPosition = new Vector2(-390f, 0f);
            var top = Box(right, "Aeronaves", new Vector2(.5f, 1f), new Vector2(0f, -81f),
                new Vector2(698f, 101f), new Color32(11, 23, 28, 241));
            MenuLabel(top, "Aeronave", 17, Muted, 19f, -10f, 138f, 28f);
            var buttons = new Button[roster.Length];
            float width = Mathf.Min(148f, (660f - Mathf.Max(0, roster.Length - 1) * 8f) / roster.Length);
            for (int i = 0; i < roster.Length; i++)
            {
                var option = roster[i];
                var button = buttons[i] = MenuButton(top, option.Label, 19f + i * (width + 8f), -45f, width, 40f);
                UnityEditor.Events.UnityEventTools.AddStringPersistentListener(button.onClick, navigation.SelectAircraft, option.Id);
            }
            var strip = Box(right, "Partida", new Vector2(.5f, 0f), new Vector2(0f, 109f),
                new Vector2(698f, 153f), new Color32(11, 23, 28, 248));
            var region = MenuLabel(strip, "", 26, Ink, 20f, -10f, 461f, 54f, FontStyle.Bold);
            var aircraft = MenuLabel(strip, "", 16, Mint, 535f, -17f, 140f, 34f);
            aircraft.alignment = TextAnchor.MiddleCenter;
            var departure = MenuLabel(strip, "", 16, Muted, 20f, -65f, 393f, 66f);
            var previous = MenuButton(strip, "?", 416f, -78f, 39f, 42f);
            var next = MenuButton(strip, "?", 464f, -78f, 39f, 42f);
            var launch = MenuButton(strip, "Voar", 535f, -73f, 138f, 50f, true);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(previous.onClick, navigation.PreviousAirport);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(next.onClick, navigation.NextAirport);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(launch.onClick, navigation.Launch);
            navigation.Configure(roster, buttons, previewPoint, scroll, list, row, launch, previous, next,
                aircraft, region, departure, status, coast, valley, null);
            AddEvents().firstSelectedGameObject = buttons[0].gameObject;
            UseMaterial(root, material);
        }

        private static Text MenuLabel(RectTransform parent, string value, int size, Color color, float x, float y,
            float width, float height, FontStyle style = FontStyle.Normal)
        {
            var rect = Rect(parent, value, Vector2.up, new Vector2(x, y), new Vector2(width, height));
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            var label = Label(rect, "Texto", value, size, color);
            label.alignment = TextAnchor.MiddleLeft;
            label.fontStyle = style;
            label.supportRichText = false;
            return label;
        }

        private static Button MenuButton(RectTransform parent, string title, float x, float y, float width, float height,
            bool primary = false)
        {
            var rect = Box(parent, title, Vector2.up, new Vector2(x, y), new Vector2(width, height),
                primary ? new Color32(151, 221, 194, 255) : new Color32(39, 65, 68, 255));
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            Label(rect, "Texto", title, 16, primary ? new Color32(12, 37, 33, 255) : Ink);
            return Button(rect);
        }

        internal static Text CreateAtmosphereStatus(FlightHud hud, Material material)
        {
            var panel = Box(hud.GetComponent<RectTransform>(), "Modo de atmosfera", Vector2.one,
                new Vector2(-140f, -82f), new Vector2(218f, 27f), Panel);
            var label = Label(panel, "Modo", "", 15, Amber);
            UseMaterial(panel, material);
            return label;
        }

        private static RectTransform CanvasRoot(string name)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            obj.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = obj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return obj.GetComponent<RectTransform>();
        }

        private static EventSystem AddEvents() =>
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).GetComponent<EventSystem>();

        private static void UseMaterial(RectTransform root, Material material)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
                graphic.material = material;
        }

        private static RectTransform Picture(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Texture2D texture)
        {
            var rect = Rect(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return rect;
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
            Label(box, "Rótulo", name, 17, ink);
            return Button(box);
        }

        private static Button Button(RectTransform box)
        {
            var image = box.GetComponent<Image>();
            image.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.colorMultiplier = 1.35f;
            colors.normalColor = new Color(0.74f, 0.76f, 0.76f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(1f, 0.97f, 0.88f);
            colors.pressedColor = new Color(0.65f, 0.83f, 0.72f);
            button.colors = colors;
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
