using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using U = UnityEngine.Object;

namespace GOverride
{
    internal sealed class SettingsPanel : IDisposable
    {
        private readonly ConfigEntry<bool> toggle, pause, russian, hostG, hostAoA, fatigue;
        private readonly ConfigEntry<Limits> choice;
        private readonly Bindings bindings;
        private readonly HostPolicy policy;
        private readonly Action reset;
        private SettingsMenu menu;
        private GameObject launcher, curtain;
        private EventSystem events;
        private bool restoreNavigation;
        private float scan;
        private RectTransform body;
        private int page;
        private float refresh;
        private string signature;
        private bool dirty;
        private bool wasListening;
        private const float Width = 604, Height = 700;
        private Font font;
        private static readonly Color teal = new Color(.37f, .89f, .82f);
        private static readonly Color grey = new Color(.72f, .79f, .82f);
        internal bool InSettings { get { return menu && menu.isActiveAndEnabled; } }
        internal bool Toggle { get { return toggle.Value; } }
        internal bool ResetOnPause { get { return pause.Value; } }
        internal Limits Selected { get { return choice.Value; } }
        internal bool Fatigue { get { return fatigue.Value; } }

        internal SettingsPanel(ConfigFile config, Bindings devices, HostPolicy network,
            ConfigEntry<bool> allowG, ConfigEntry<bool> allowAoA, Action resetFlight)
        {
            bindings = devices;
            policy = network;
            hostG = allowG;
            hostAoA = allowAoA;
            reset = resetFlight;
            toggle = config.Bind("Pilot", "Toggle", true, "Press to switch. False means hold.");
            pause = config.Bind("Pilot", "ResetOnPause", true, "Restore limits on pause or focus loss in Toggle mode.");
            choice = config.Bind("Pilot", "Override", Limits.Both, "Local override selection: G, AoA, Both.");
            if (choice.Value == Limits.None || (choice.Value & ~Limits.Both) != 0) choice.Value = Limits.Both;
            fatigue = config.Bind("Pilot", "WingFatigue", false,
                "Experimental wing joint fatigue across the sortie (single player only).");
            russian = config.Bind("Display", "Russian", Application.systemLanguage == SystemLanguage.Russian,
                "Use Russian for the mod settings. HUD labels stay compact.");
        }

        internal void Tick(float now)
        {
            if (!InSettings)
            {
                if (events || curtain || bindings.Capturing) Close();
                if ((GameManager.gameState == GameState.SinglePlayer ||
                    GameManager.gameState == GameState.Multiplayer) && !GameplayUI.GameIsPaused &&
                    !CursorManager.GetFlag(CursorFlags.GameMenu)) return;
                if (now < scan) return;
                scan = now + .45f;
                menu = U.FindFirstObjectByType<SettingsMenu>();
                if (!InSettings) return;
            }
            if (curtain)
            {
                RectTransform frame = curtain.transform as RectTransform;
                if (body && frame && frame.rect.width > 0 && frame.rect.height > 0)
                    body.localScale = Vector3.one * Mathf.Min(1, (frame.rect.width - 16)/Width, (frame.rect.height - 16)/Height);
                if (dirty || wasListening != bindings.Capturing || now >= refresh) UpdatePanel(now);
            }
            if (!launcher)
            {
                Transform left = menu.transform.Find("LeftPanel");
                if (!left) return;
                launcher = new GameObject("GOverride.Settings", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                var rect = (RectTransform)launcher.transform;
                rect.SetParent(left, false);
                rect.anchorMin = new Vector2(0, 1);
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(.5f, 1);
                rect.sizeDelta = new Vector2(-32, 46);
                rect.anchoredPosition = new Vector2(0, -76);
                var bg = launcher.GetComponent<Image>();
                bg.color = new Color(.22f, .34f, .39f, .98f);
                Button button = launcher.GetComponent<Button>();
                button.targetGraphic = bg;
                var colors = button.colors;
                colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f);
                colors.pressedColor = new Color(.7f, .7f, .7f);
                button.colors = colors;
                button.onClick.AddListener(Open);

                var caption = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                var t = caption.GetComponent<TextMeshProUGUI>();
                t.rectTransform.SetParent(rect, false);
                t.rectTransform.anchorMin = Vector2.zero;
                t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.sizeDelta = new Vector2(-14, -4);
                t.rectTransform.anchoredPosition = Vector2.zero;
                t.raycastTarget = false;
                var reference = left.GetComponentInChildren<TMP_Text>(true);
                if (reference && reference.font) t.font = reference.font;
                t.alignment = TextAlignmentOptions.Center;
                t.enableAutoSizing = true;
                t.fontSizeMin = 11;
                t.fontSizeMax = 18;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.text = "G-OVERRIDE";
            }
        }

        private void Open()
        {
            if (curtain || !InSettings) return;
            // Keep clicks and gamepad navigation away from the settings underneath.
            curtain = new GameObject("GOverride.Modal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)curtain.transform;
            rect.SetParent(menu.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            curtain.GetComponent<Image>().color = new Color(.015f,.034f,.05f,.75f);
            events = EventSystem.current;
            if (events)
            {
                restoreNavigation = events.sendNavigationEvents;
                events.sendNavigationEvents = false;
                events.SetSelectedGameObject(null);
            }
            if (!font)
                font = Font.CreateDynamicFontFromOSFont(new string[]{"Segoe UI","Arial","Liberation Sans"}, 18);
            page = 0;
            dirty = true;
            UpdatePanel(Time.realtimeSinceStartup);
        }

        private void Close()
        {
            bindings.CancelCapture();
            if (events) events.sendNavigationEvents = restoreNavigation;
            events = null;
            if (curtain) U.Destroy(curtain);
            curtain = null;
            body = null;
            signature = null;
        }

        private string T(string ru, string en) { return russian.Value ? ru : en; }

        // All coordinates are in the game's CanvasScaler units. Use the same
        // top-left origin for text and hit targets, including ultrawide displays.
        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        private void Label(Transform parent, string value, float x, float y, float w, float h, int size,
                           Color color, bool bold = false, bool centered = false)
        {
            // RuWing leaves this name prefix alone. The bilingual panel already
            // localizes its own captions; a second translation would mix languages.
            var label = Box(parent,"RuWing.GOverride.Caption",x,y,w,h).gameObject.AddComponent<Text>();
            label.raycastTarget = false;
            label.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = size;
            label.text = value;
        }

        private void RowLabel(string text, int y, int width, int size, Color color, bool bold = false)
        {
            Label(body, text, 24, y, width, 30, size, color, bold);
        }

        private void Control(string text, string name, int x, int y, int w, bool selected,
                             Action click, bool available = true)
        {
            RectTransform rect = Box(body, name, x, y, w, 36);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = selected ? new Color(.10f,.43f,.40f) : new Color(.20f,.265f,.31f);
            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = image;
            btn.interactable = available;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.3f,1.3f,1.3f);
            colors.pressedColor = new Color(.7f,.7f,.7f);
            btn.colors = colors;
            btn.onClick.AddListener(delegate { click(); dirty = true; });
            Label(rect,text,6,2,w-12,32,17,available ? Color.white : grey,selected,true);
        }

        private void UpdatePanel(float now)
        {
            refresh = now + .5f;
            bool busy = bindings.Capturing;
            wasListening = busy;
            List<Bindings.Row> rows = bindings.Rows(russian.Value);
            var key = new StringBuilder(policy.Status);
            foreach (var row in rows)
                key.Append('|').Append(row.DeviceName).Append(row.ButtonName).Append(row.Offline).Append(row.Conflict);
            string next = key.ToString();
            if (!dirty && next == signature) return;
            signature = next;
            dirty = false;
            if (body)
            {
                body.gameObject.SetActive(false);
                U.Destroy(body.gameObject);
            }
            body = Box(curtain.transform, "GOverride.Panel", 0, 0, Width, Height);
            body.anchorMin = body.anchorMax = body.pivot = new Vector2(.5f,.5f);
            body.anchoredPosition = Vector2.zero;
            body.gameObject.AddComponent<Image>().color = new Color(.085f,.125f,.155f,.992f);
            Box(body,"Accent",0,0,Width,3).gameObject.AddComponent<Image>().color = teal;
            RowLabel("G-OVERRIDE",21,320,23,Color.white,true);
            Control(T("EN","RU"), "Language", 390,18,64,false,delegate { russian.Value = !russian.Value; },!busy);
            Control(busy ? T("Отмена","Cancel") : T("Готово","Done"), "Done",462,18,118,true,
                delegate { if (bindings.Capturing) bindings.CancelCapture(); else Close(); });

            RowLabel(T("УПРАВЛЕНИЕ","CONTROLS"),65,550,15,teal,true);
            Control(T("Переключение","Toggle"),"Toggle",24,99,274,Toggle,delegate { Mode(true); },!busy);
            Control(T("Удержание","Hold"),"Hold",306,99,274,!Toggle,delegate { Mode(false); },!busy);
            if (Toggle)
            {
                RowLabel(T("Возвращать ограничения при паузе или Alt+Tab","Restore limits on pause or Alt+Tab"),
                    147,453,17,Color.white);
                Control(OnOff(pause), "ResetOnPause",488,144,92,pause.Value,delegate {
                    pause.Value = !pause.Value;
                    if (pause.Value) reset();
                }, !busy);
            }
            else RowLabel(T("Отпустите все назначенные кнопки для возврата защиты.",
                "Release all bound buttons to restore limits."),147,550,16,grey);

            RowLabel(T("КАКИЕ ОГРАНИЧЕНИЯ СНИМАТЬ","LIMITS TO OVERRIDE"),191,550,15,teal,true);
            Control(T("Перегрузка","G"),"G",24,225,180,Selected==Limits.G,delegate { Select(Limits.G); },!busy);
            Control(T("Угол атаки","AoA"),"AoA",212,225,180,Selected==Limits.AoA,delegate { Select(Limits.AoA); },!busy);
            Control("G + AoA","Both",400,225,180,Selected==Limits.Both,delegate { Select(Limits.Both); },!busy);
            RowLabel(T("Стабилизация сохраняется. Возможны срыв и поломка.",
                "Stability setting unchanged. Stall and damage possible."),264,550,16,grey);

            RowLabel(T("НАЗНАЧЕНИЕ КНОПОК","BINDINGS"),304,370,15,teal,true);
            int pages = Math.Max(1, (rows.Count + 2)/3);
            page = Math.Min(page, pages - 1);
            if (pages > 1)
            {
                Control("<","Previous",426,301,40,false,delegate{ --page; },page>0 && !busy);
                Label(body,(page+1)+" / "+pages,468,304,70,30,15,grey,false,true);
                Control(">","Next",540,301,40,false,delegate{ ++page; },page<pages-1 && !busy);
            }
            bool duplicate = false, conflict = false;
            for (int i = page*3; i < Math.Min(rows.Count, page*3+3); ++i)
            {
                int index = i, y = 344+(i%3)*43;
                var row = rows[i];
                duplicate |= row.Duplicate;
                conflict |= row.Conflict;
                RowLabel(row.DeviceName + (row.Offline ? T(" (отключено)"," (offline)") : ""),
                    y+3,228,17,row.Offline ? grey : Color.white);
                Control(row.ButtonName+(row.Conflict ? " *" : ""),"Bind"+i,260,y,201,row.Listening,
                    delegate { bindings.Listen(index); }, !busy && !row.Offline);
                Control(T("Очистить","Clear"),"Clear"+i,469,y,111,false,delegate { bindings.Clear(index); },!busy && row.Bound);
            }
            if (rows.Count == 0) RowLabel(T("Ожидание устройств ввода…","Waiting for input devices…"),349,550,16,grey);
            if (busy) RowLabel(T("Нажмите кнопку. Для отмены — Esc. Ожидание 12 секунд.",
                "Press a button. Esc cancels. Listening for 12 seconds."),469,552,15,teal);
            else
            {
                if (conflict) RowLabel(T("* Уже используется в игре.","* Already bound in game."),465,550,14,new Color(1,.75f,.39f));
                if (duplicate) RowLabel(T("Одинаковые устройства различаются по порядку подключения.",
                    "Identical devices use connection order."),486,550,14,grey);
            }

            Box(body,"Rule",24,518,556,1).gameObject.AddComponent<Image>().color = new Color(.29f,.37f,.41f);
            RowLabel(T("ПРАВИЛА ХОСТА","HOST RULES"),524,550,15,teal,true);
            if (policy.Online && !policy.IsHost)
            {
                RowLabel(T("Разрешения задаёт хост текущей игры.","Controlled by the current host."),560,550,17,Color.white);
                RowLabel(GrantSummary(),595,550,17,grey);
            }
            else
            {
                RowLabel(T("Разрешить снятие ограничения G","Allow G override"),562,450,17,Color.white);
                Control(OnOff(hostG),"HostG",488,559,92,hostG.Value,delegate { hostG.Value = !hostG.Value; },!busy);
                RowLabel(T("Разрешить снятие защиты по углу атаки","Allow AoA override"),604,450,17,Color.white);
                Control(OnOff(hostAoA),"HostAoA",488,601,92,hostAoA.Value,delegate { hostAoA.Value = !hostAoA.Value; },!busy);
            }
            Box(body,"FatigueRule",24,646,556,1).gameObject.AddComponent<Image>().color = new Color(.29f,.37f,.41f);
            RowLabel(T("Усталость крыла · одиночный вылет", "Wing fatigue · single player"),
                656,450,17,Color.white);
            Control(OnOff(fatigue),"WingFatigue",488,653,92,Fatigue,delegate { fatigue.Value = !Fatigue; }, !busy && !policy.Online);
        }

        private string GrantSummary()
        {
            string status = policy.Status;
            if (status == HostProtocol.Describe(Limits.G)) return T("Разрешено только G","Only G allowed");
            if (status == HostProtocol.Describe(Limits.AoA)) return T("Разрешён только AoA","Only AoA allowed");
            if (status == HostProtocol.Describe(Limits.Both)) return T("Разрешены G и AoA","G and AoA allowed");
            return T("Нет разрешения хоста","No host permission");
        }

        private string OnOff(ConfigEntry<bool> e) { return e.Value ? T("Вкл.","On") : T("Выкл.","Off"); }
        private void Mode(bool value) { if (value != Toggle) { toggle.Value = value; reset(); } }
        private void Select(Limits value) { if (value != Selected) { choice.Value = value; reset(); } }

        public void Dispose()
        {
            Close();
            if (launcher) U.Destroy(launcher);
            if (font) U.Destroy(font);
        }
    }
}
