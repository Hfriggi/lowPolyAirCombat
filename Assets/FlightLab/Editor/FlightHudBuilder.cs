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
            Label(Rect(card, "Região", new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(460f, 45f)),
                "Região", region, 29, Ink);
            var chart = Picture(card, "Carta", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(455f, 455f), texture);
            Label(Rect(chart, "Norte", new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(32f, 26f)), "Norte", "N", 19, Ink);
            var marker = Rect(chart, "Aeronave", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            Label(marker, "Rumo da aeronave", "▲", 22, Amber).gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            var status = Label(Rect(card, "Estado", new Vector2(0.46f, 0f), new Vector2(0f, 42f), new Vector2(420f, 25f)),
                "Estado", "", 17, Ink);
            Label(Rect(card, "Legenda", new Vector2(0.5f, 0f), new Vector2(0f, 19f), new Vector2(420f, 23f)),
                "Legenda", "▲ Você     ━ Pista     M / Esc  Fechar", 15, Amber);
            var map = overlay.gameObject.AddComponent<FlightMapOverlay>();
            map.Configure(plane, marker, status);
            overlay.gameObject.SetActive(false);
            UseMaterial(overlay, material);
            return map;
        }

        internal static void CreateMenu(Texture2D coast, Texture2D valley, Material material,
            FlightAircraftOption[] roster, Transform previewPoint)
        {
            var root = CanvasRoot("Menu principal");
            var navigation = root.gameObject.AddComponent<FlightLabNavigation>();
            var rail = Box(root, "Seleção de voo", new Vector2(0f, 0.5f), new Vector2(268f, 0f),
                new Vector2(536f, 720f), new Color32(14, 25, 31, 248));
            rail.anchorMin = Vector2.zero;
            rail.anchorMax = Vector2.up;
            rail.sizeDelta = new Vector2(536f, 0f);
            rail.anchoredPosition = new Vector2(268f, 0f);
            Box(rail, "Linha", new Vector2(0f, 1f), new Vector2(71f, -54f), new Vector2(50f, 3f), Amber);
            MenuText(rail, "Nome", "FlightLab", 56, Ink, -112f, FontStyle.Bold);
            MenuText(rail, "Aeronave", "Escolha a aeronave", 17, Ink, -184f);
            var buttons = new Button[roster.Length];
            for (int i = 0; i < roster.Length; i++)
            {
                var option = roster[i];
                var tab = Box(rail, option.Label, new Vector2(0f, 1f), new Vector2(115f + i * 145f, -226f),
                    new Vector2(138f, 44f), new Color32(43, 60, 61, 255));
                Label(tab, "Aeronave", option.Label, 18, Ink);
                var button = buttons[i] = Button(tab);
                UnityEditor.Events.UnityEventTools.AddStringPersistentListener(button.onClick, navigation.SelectAircraft, option.Id);
            }
            navigation.Configure(roster, buttons, previewPoint);
            MenuText(rail, "Mapa", "Escolha o mapa", 17, Ink, -293f);
            RegionButton(rail, "Ilha da Bruma", "Pista costeira · colinas e mar", -363f, coast, navigation.FlyCoast);
            RegionButton(rail, "Serra Âmbar", "Pista no vale · cristas rochosas", -474f, valley, navigation.FlyValley);
            var exit = Button(Box(rail, "Sair", new Vector2(0f, 1f), new Vector2(101f, -567f), new Vector2(110f, 38f),
                new Color32(39, 55, 58, 255)));
            Label(exit.GetComponent<RectTransform>(), "Rótulo", "Sair", 17, Ink);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(exit.onClick, navigation.Quit);
            AddEvents().firstSelectedGameObject = buttons[0].gameObject;
            UseMaterial(root, material);
        }

        internal static Text CreateAtmosphereStatus(FlightHud hud, Material material)
        {
            var panel = Box(hud.GetComponent<RectTransform>(), "Modo de atmosfera", Vector2.one,
                new Vector2(-140f, -82f), new Vector2(218f, 27f), Panel);
            var label = Label(panel, "Modo", "", 15, Amber);
            UseMaterial(panel, material);
            return label;
        }

        private static void MenuText(RectTransform rail, string name, string value, int size, Color color, float y,
            FontStyle style = FontStyle.Normal)
        {
            var label = Label(Rect(rail, name, new Vector2(0f, 1f), new Vector2(251f, y), new Vector2(410f, size + 15f)),
                name, value, size, color);
            label.alignment = TextAnchor.MiddleLeft;
            label.fontStyle = style;
        }

        private static Button RegionButton(RectTransform rail, string name, string description, float y, Texture2D texture,
            UnityEngine.Events.UnityAction action)
        {
            var tile = Box(rail, name, new Vector2(0f, 1f), new Vector2(267f, y), new Vector2(442f, 100f),
                new Color32(34, 51, 55, 255));
            var button = Button(tile);
            Picture(tile, "Relevo", new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(80f, 80f), texture);
            var title = Label(Rect(tile, "Título", new Vector2(0f, 0.5f), new Vector2(247f, 16f), new Vector2(285f, 34f)),
                "Título", name, 25, Ink);
            title.alignment = TextAnchor.MiddleLeft;
            title.fontStyle = FontStyle.Bold;
            var sub = Label(Rect(tile, "Descrição", new Vector2(0f, 0.5f), new Vector2(247f, -17f), new Vector2(285f, 28f)),
                "Descrição", description, 16, Muted);
            sub.alignment = TextAnchor.MiddleLeft;
            Label(Rect(tile, "Indicação", new Vector2(1f, 0.5f), new Vector2(-26f, 1f), new Vector2(32f, 32f)),
                "Indicação", "›", 36, Amber);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick, action);
            return button;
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
