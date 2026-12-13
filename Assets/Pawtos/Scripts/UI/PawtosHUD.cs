using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Pawtos
{
    /// <summary>
    /// All on-screen UI, built in code with uGUI:
    ///  - evil eye coin counter (top-left) with a pop animation
    ///  - current objective
    ///  - circular minimap (top-right) rendered by an overhead camera, with the cat's arrow, coins and objective
    ///  - full island map (M)
    ///  - dialog / message box, interaction prompt, jump-charge meter, first-person crosshair
    ///  - controls help (H) and the story intro
    /// </summary>
    public class PawtosHUD : MonoBehaviour
    {
        Font font;
        RectTransform canvasRect;
        Text coinText, objectiveText, messageSpeaker, messageBody, promptText, helpText, viewText;
        RectTransform coinIcon, messagePanel, promptPanel, helpPanel, chargeBar, chargeFill, crosshair;
        CanvasGroup messageGroup;
        float messageUntil, coinPop;

        // Map
        Camera miniCam, bigCam;
        RenderTexture miniRT, bigRT;
        RectTransform miniRoot, miniArrow, miniObjective, bigRoot, bigArrow, bigObjective;
        readonly List<RectTransform> miniDots = new List<RectTransform>();
        readonly List<RectTransform> bigDots = new List<RectTransform>();
        Sprite dotSprite, arrowSprite, circleSprite, ringSprite, eyeSprite;
        const float MiniSize = 230f, BigSize = 640f, MiniRange = 38f;
        int frame;

        // Intro
        RectTransform introPanel;
        Text introText, introHint;
        CanvasGroup introGroup;

        PawtosGame game;

        public bool BigMapOpen => bigRoot && bigRoot.gameObject.activeSelf;

        public void Build(PawtosGame g)
        {
            game = g;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            eyeSprite = Proc.ToSprite(Proc.EvilEyeIcon(128));
            dotSprite = Proc.ToSprite(Proc.Rings(32, (1f, Color.white)));
            circleSprite = Proc.ToSprite(Proc.Rings(256, (1f, Color.white)));
            ringSprite = Proc.ToSprite(Proc.Rings(256, (1f, new Color(.98f, .85f, .5f)), (.93f, new Color(.08f, .2f, .45f)), (.9f, new Color(0, 0, 0, 0))));
            arrowSprite = Proc.ToSprite(Proc.Arrow(64));

            var canvasGO = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            canvasRect = canvasGO.GetComponent<RectTransform>();

            BuildCoinCounter();
            BuildMinimap();
            BuildBigMap();
            BuildMessage();
            BuildPrompt();
            BuildHelp();
            BuildCharge();
            BuildIntro();
        }

        // ------------------------------------------------------------------ uGUI helpers

        RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        Image Img(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
        {
            var r = Rect(name, parent, anchor, pivot, pos, size);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color; img.sprite = sprite; img.raycastTarget = false;
            return img;
        }

        Text Txt(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color, bool shadow = true)
        {
            var r = Rect(name, parent, anchor, pivot, pos, size);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = color; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow)
            {
                var o = r.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, .75f); o.effectDistance = new Vector2(2, -2);
            }
            return t;
        }

        static readonly Color Panel = new Color(.03f, .09f, .16f, .72f);
        static readonly Color Cream = new Color(1f, .96f, .86f);
        static readonly Color Gold = new Color(1f, .82f, .35f);

        // ------------------------------------------------------------------ coin counter + objective

        void BuildCoinCounter()
        {
            var panel = Img("Coin Panel", canvasRect, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -28), new Vector2(300, 92), Panel).rectTransform;
            coinIcon = Img("Evil Eye Icon", panel, new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(52, 0), new Vector2(72, 72), Color.white, eyeSprite).rectTransform;
            Txt("Coin Label", panel, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(100, 22), new Vector2(200, 30), 20, TextAnchor.MiddleLeft, new Color(.75f, .85f, 1f)).text = "EVIL EYE COINS";
            coinText = Txt("Coin Count", panel, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(100, -12), new Vector2(200, 50), 42, TextAnchor.MiddleLeft, Gold);
            coinText.fontStyle = FontStyle.Bold;

            var obj = Img("Objective Panel", canvasRect, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -130), new Vector2(460, 64), Panel).rectTransform;
            Txt("Objective Label", obj, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -6), new Vector2(430, 22), 16, TextAnchor.UpperLeft, new Color(.6f, .8f, 1f)).text = "OBJECTIVE";
            objectiveText = Txt("Objective", obj, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -26), new Vector2(430, 34), 22, TextAnchor.UpperLeft, Cream);
        }

        public void SetCoins(int have, int total, bool pop)
        {
            coinText.text = have + " / " + total;
            if (pop) coinPop = 1f;
        }

        public void SetObjective(string text) => objectiveText.text = text;

        // ------------------------------------------------------------------ minimap

        Camera MakeMapCamera(string name, RenderTexture rt, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = size;
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.12f, .45f, .62f);
            cam.nearClipPlane = 1f; cam.farClipPlane = 400f;
            cam.transform.rotation = Quaternion.Euler(90, 0, 0); // north (+Z) is up on the map
            cam.enabled = false;  // rendered manually
            go.AddComponent<NoFogCamera>();
            return cam;
        }

        void BuildMinimap()
        {
            miniRT = new RenderTexture(512, 512, 16) { name = "Minimap RT" };
            miniCam = MakeMapCamera("Minimap Camera", miniRT, MiniRange);

            miniRoot = Rect("Minimap", canvasRect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -28), new Vector2(MiniSize, MiniSize));
            var maskImg = Img("Mask", miniRoot, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(MiniSize, MiniSize), Color.white, circleSprite);
            maskImg.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var raw = Rect("Map View", maskImg.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(MiniSize, MiniSize)).gameObject.AddComponent<RawImage>();
            raw.texture = miniRT; raw.raycastTarget = false;
            // Dots live inside the mask so they get clipped at the edge.
            for (int i = 0; i < 200; i++)
            {
                var d = Img("Coin Dot", maskImg.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(9, 9), Gold, dotSprite).rectTransform;
                d.gameObject.SetActive(false);
                miniDots.Add(d);
            }
            Img("Ring", miniRoot, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(MiniSize + 14, MiniSize + 14), Color.white, ringSprite);
            miniObjective = Img("Objective Marker", miniRoot, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(18, 18), new Color(.3f, 1f, .5f), dotSprite).rectTransform;
            miniArrow = Img("You", miniRoot, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(28, 28), Color.white, arrowSprite).rectTransform;
            var n = Txt("North", miniRoot, new Vector2(.5f, 1f), new Vector2(.5f, .5f), new Vector2(0, 2), new Vector2(30, 30), 20, TextAnchor.MiddleCenter, Gold);
            n.text = "N"; n.fontStyle = FontStyle.Bold;
            var hint = Txt("Map Hint", miniRoot, new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(0, -10), new Vector2(240, 24), 16, TextAnchor.UpperCenter, Cream);
            hint.text = "[M] Island map";
            viewText = Txt("View Mode", miniRoot, new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(0, -32), new Vector2(240, 24), 16, TextAnchor.UpperCenter, new Color(.7f, .85f, 1f));
        }

        void BuildBigMap()
        {
            bigRT = new RenderTexture(1024, 1024, 16) { name = "Island Map RT" };
            bigRoot = Img("Island Map", canvasRect, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(BigSize + 40, BigSize + 90), new Color(.05f, .1f, .18f, .92f)).rectTransform;
            var title = Txt("Map Title", bigRoot, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -8), new Vector2(BigSize, 40), 30, TextAnchor.MiddleCenter, Gold);
            title.text = "THE ISLAND"; title.fontStyle = FontStyle.Bold;
            var frameImg = Img("Map Frame", bigRoot, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -12), new Vector2(BigSize + 8, BigSize + 8), new Color(.98f, .85f, .5f));
            var raw = Rect("Map View", frameImg.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(BigSize, BigSize)).gameObject.AddComponent<RawImage>();
            raw.texture = bigRT; raw.raycastTarget = false;
            for (int i = 0; i < 200; i++)
            {
                var d = Img("Coin Dot", raw.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(9, 9), Gold, dotSprite).rectTransform;
                d.gameObject.SetActive(false);
                bigDots.Add(d);
            }
            bigObjective = Img("Objective Marker", raw.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(22, 22), new Color(.3f, 1f, .5f), dotSprite).rectTransform;
            bigArrow = Img("You", raw.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(30, 30), Color.white, arrowSprite).rectTransform;
            Txt("Legend", bigRoot, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 6), new Vector2(BigSize, 30), 18, TextAnchor.MiddleCenter, Cream).text =
                "Orange arrow: you     Gold: evil eye coins     Green: objective     [M] close";
            bigRoot.gameObject.SetActive(false);
        }

        public void ToggleBigMap()
        {
            bool open = !bigRoot.gameObject.activeSelf;
            bigRoot.gameObject.SetActive(open);
            if (open && !bigCam)
            {
                float extent = game.Layout.mapExtent;
                bigCam = MakeMapCamera("Island Map Camera", bigRT, extent);
                bigCam.transform.position = new Vector3(0, 200, 0);
            }
            if (open) bigCam.Render();
        }

        void UpdateMaps()
        {
            var cat = game.Cat;
            if (!cat) return;
            Vector3 p = cat.transform.position;
            float heading = cat.transform.eulerAngles.y;
            List<EvilEyeCoin> coins = game.Coins;
            Vector3? objective = game.ObjectiveTarget;

            // Minimap follows the cat; render at ~30 fps to save time.
            miniCam.transform.position = new Vector3(p.x, p.y + 150f, p.z);
            if ((frame++ & 1) == 0) miniCam.Render();
            miniArrow.localEulerAngles = new Vector3(0, 0, -heading);
            float scale = (MiniSize * .5f) / MiniRange;
            int used = 0;
            for (int i = 0; i < coins.Count && used < miniDots.Count; i++)
            {
                if (!coins[i]) continue;
                Vector3 d = coins[i].transform.position - p;
                Vector2 m = new Vector2(d.x, d.z) * scale;
                if (m.magnitude > MiniSize * .5f) continue;
                miniDots[used].anchoredPosition = m;
                miniDots[used].gameObject.SetActive(true);
                used++;
            }
            for (int i = used; i < miniDots.Count; i++) if (miniDots[i].gameObject.activeSelf) miniDots[i].gameObject.SetActive(false);

            miniObjective.gameObject.SetActive(objective.HasValue);
            if (objective.HasValue)
            {
                Vector3 d = objective.Value - p;
                Vector2 m = new Vector2(d.x, d.z) * scale;
                float max = MiniSize * .5f - 6f;
                if (m.magnitude > max) m = m.normalized * max;    // pin to the rim, pointing the way
                miniObjective.anchoredPosition = m;
                float pulse = 1f + Mathf.Sin(Time.time * 5f) * .15f;
                miniObjective.localScale = Vector3.one * pulse;
            }

            if (BigMapOpen)
            {
                float extent = game.Layout.mapExtent;
                float s = (BigSize * .5f) / extent;
                bigArrow.anchoredPosition = new Vector2(p.x, p.z) * s;
                bigArrow.localEulerAngles = new Vector3(0, 0, -heading);
                used = 0;
                for (int i = 0; i < coins.Count && used < bigDots.Count; i++)
                {
                    if (!coins[i]) continue;
                    bigDots[used].anchoredPosition = new Vector2(coins[i].transform.position.x, coins[i].transform.position.z) * s;
                    bigDots[used].gameObject.SetActive(true);
                    used++;
                }
                for (int i = used; i < bigDots.Count; i++) if (bigDots[i].gameObject.activeSelf) bigDots[i].gameObject.SetActive(false);
                bigObjective.gameObject.SetActive(objective.HasValue);
                if (objective.HasValue) bigObjective.anchoredPosition = new Vector2(objective.Value.x, objective.Value.z) * s;
            }
        }

        // ------------------------------------------------------------------ messages / prompts

        void BuildMessage()
        {
            messagePanel = Img("Message Panel", canvasRect, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 40), new Vector2(980, 130), Panel).rectTransform;
            messageGroup = messagePanel.gameObject.AddComponent<CanvasGroup>();
            messageSpeaker = Txt("Speaker", messagePanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -10), new Vector2(900, 30), 22, TextAnchor.UpperLeft, Gold);
            messageSpeaker.fontStyle = FontStyle.Bold;
            messageBody = Txt("Body", messagePanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -42), new Vector2(930, 80), 24, TextAnchor.UpperLeft, Cream);
            messageGroup.alpha = 0;
        }

        public void ShowMessage(string speaker, string body, float seconds)
        {
            messageSpeaker.text = speaker;
            messageBody.rectTransform.anchoredPosition = new Vector2(24, string.IsNullOrEmpty(speaker) ? -22 : -42);
            messageBody.text = body;
            messageUntil = Time.time + seconds;
        }

        void BuildPrompt()
        {
            promptPanel = Img("Prompt", canvasRect, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 190), new Vector2(420, 46), Panel).rectTransform;
            promptText = Txt("Prompt Text", promptPanel, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(400, 40), 22, TextAnchor.MiddleCenter, Cream);
            promptPanel.gameObject.SetActive(false);
            crosshair = Img("Crosshair", canvasRect, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(8, 8), new Color(1, 1, 1, .8f), dotSprite).rectTransform;
            crosshair.gameObject.SetActive(false);
        }

        public void SetPrompt(string text)
        {
            bool on = !string.IsNullOrEmpty(text);
            if (promptPanel.gameObject.activeSelf != on) promptPanel.gameObject.SetActive(on);
            if (on) promptText.text = "[E]  " + text;
        }

        void BuildHelp()
        {
            helpPanel = Img("Controls", canvasRect, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 28), new Vector2(380, 360), Panel).rectTransform;
            helpText = Txt("Controls Text", helpPanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -12), new Vector2(350, 340), 17, TextAnchor.UpperLeft, Cream);
            helpText.lineSpacing = 1.1f;
            helpText.text =
                "<b><color=#FFD15A>CAT CONTROLS</color></b>\n" +
                "WASD  move     Mouse  look\n" +
                "Shift  sprint     Ctrl / C  sneak\n" +
                "Space  jump  (<i>hold</i> to charge a big leap)\n" +
                "Right Mouse  pounce\n" +
                "Left Mouse  paw swat\n" +
                "Jump at ledges to climb up\n" +
                "Jump at tree trunks to climb\n" +
                "Q  meow     E  interact\n" +
                "V  first / third person\n" +
                "M  island map     Wheel  zoom\n" +
                "Esc  free mouse     H  hide help";
            helpText.supportRichText = true;
        }

        public void ToggleHelp() => helpPanel.gameObject.SetActive(!helpPanel.gameObject.activeSelf);

        void BuildCharge()
        {
            chargeBar = Img("Charge Bar", canvasRect, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -90), new Vector2(160, 12), new Color(0, 0, 0, .55f)).rectTransform;
            chargeFill = Img("Charge Fill", chargeBar, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(2, 0), new Vector2(0, 8), Gold).rectTransform;
            chargeBar.gameObject.SetActive(false);
        }

        public void SetViewMode(bool firstPerson)
        {
            viewText.text = firstPerson ? "[V] First person" : "[V] Third person";
            crosshair.gameObject.SetActive(firstPerson);
        }

        // ------------------------------------------------------------------ intro

        void BuildIntro()
        {
            introPanel = Img("Intro", canvasRect, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(4000, 3000), new Color(.01f, .03f, .07f, .93f)).rectTransform;
            introGroup = introPanel.gameObject.AddComponent<CanvasGroup>();
            var eye = Img("Intro Eye", introPanel, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 230), new Vector2(110, 110), Color.white, eyeSprite);
            introText = Txt("Intro Text", introPanel, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 20), new Vector2(1100, 300), 34, TextAnchor.MiddleCenter, Cream);
            introText.lineSpacing = 1.15f;
            introText.supportRichText = true;
            introHint = Txt("Intro Hint", introPanel, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -240), new Vector2(1100, 40), 22, TextAnchor.MiddleCenter, new Color(.6f, .8f, 1f));
            introHint.text = "Press SPACE or click to continue   •   ENTER to skip";
            introPanel.gameObject.SetActive(false);
        }

        public IEnumerator PlayIntro(string[] pages, Action onDone)
        {
            introPanel.gameObject.SetActive(true);
            introGroup.alpha = 1;
            for (int i = 0; i < pages.Length; i++)
            {
                introText.text = pages[i];
                var c = introText.color;
                for (float t = 0; t < 1f; t += Time.deltaTime * 2.5f) { introText.color = new Color(c.r, c.g, c.b, t); yield return null; }
                introText.color = new Color(c.r, c.g, c.b, 1);
                yield return null;
                bool skip = false;
                while (true)
                {
                    introHint.color = new Color(.6f, .8f, 1f, .55f + Mathf.Sin(Time.time * 4f) * .35f);
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Escape)) { skip = true; break; }
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) break;
                    yield return null;
                }
                if (skip) break;
            }
            for (float t = 1; t > 0; t -= Time.deltaTime * 2f) { introGroup.alpha = t; yield return null; }
            introPanel.gameObject.SetActive(false);
            onDone?.Invoke();
        }

        // ------------------------------------------------------------------ per frame

        void LateUpdate()
        {
            if (!game) return;
            UpdateMaps();

            coinPop = Mathf.MoveTowards(coinPop, 0, Time.deltaTime * 3f);
            coinIcon.localScale = Vector3.one * (1f + coinPop * .35f);
            coinIcon.localEulerAngles = new Vector3(0, 0, Mathf.Sin(coinPop * Mathf.PI * 3f) * 12f * coinPop);

            float target = Time.time < messageUntil ? 1f : 0f;
            messageGroup.alpha = Mathf.MoveTowards(messageGroup.alpha, target, Time.deltaTime * 4f);

            var cat = game.Cat;
            bool charging = cat && cat.IsCharging && cat.Charge01 > .12f;
            if (chargeBar.gameObject.activeSelf != charging) chargeBar.gameObject.SetActive(charging);
            if (charging) chargeFill.sizeDelta = new Vector2(156f * cat.Charge01, 8);
        }
    }
}
