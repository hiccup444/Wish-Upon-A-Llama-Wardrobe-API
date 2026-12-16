using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        const int rose = 0xffd4d5, gold = 0xffd47e, cream = 0xfffcf7, paper = 0xfff0e4, peach = 0xf2c6af;
        static readonly Color inkLight = Colour(0x99504a);
        RectTransform popup, stage, views;
        readonly Button[] frameKeys = new Button[4];
        Button motion;
        Image thumbnail;

        static Color32 Colour(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        static Image Fill(Transform parent, float x, float y, float w, float h, int rgb)
        {
            var image = Box(parent, "Fill", x, y, w, h).gameObject.AddComponent<Image>();
            image.color = Colour(rgb);
            image.raycastTarget = false;
            return image;
        }

        static RectTransform Board(Transform root, string name, int w, int h)
        {
            var r = Box(root, name, 0, 0, w, h);
            Skin(r,w,h);
            return r;
        }

        static void Skin(RectTransform r, int w, int h)
        {
            Fill(r, 0, 0, w, h-10, 0x603744);
            Fill(r, 0, 0, w-10, h, 0x603744);
            Fill(r, 0, 0, w-10, h-10, 0x794447);
            Fill(r, 0, 0, w-21, h-27, 0xa75f52);
            Fill(r, 0, 0, w-30, h-36, 0xffdcc6);
            Fill(r, 0, 0, w-34, h-40, 0xecac91);
            Fill(r, 0, 0, w-42, h-47, 0xffe1c8);
            Fill(r, 0, 0, w-47, h-52, peach);
        }

        static void Rule(Transform parent, int y, int w)
        {
            Fill(parent, 0, y, w, 2, 0xd68f77);
            Fill(parent, 0, y-2, w, 2, 0xffdfc6);
        }

        TMP_Text Label(Transform parent, string value, float x, float y, float w, int size)
        {
            var label = Text(parent, value, x+w/2, y, w, size);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            return label;
        }

        static TMP_Text Caption(Button b) { return b.GetComponentInChildren<TMP_Text>(true); }

        static void Paint(Button b, int color)
        {
            b.image.color = Colour(color);
            b.transform.GetChild(0).GetComponent<Image>().color =
                Colour(color == gold ? 0xd49751 : color == cream || color == paper ? 0xe6aa8b : 0xd5847b);
        }

        Button Key(Transform root, string name, int x, int y, int w, int h, int color, Action action, int size = 17)
        {
            var back = Box(root, name, x, y, w, h);
            var image = back.gameObject.AddComponent<Image>();
            var b = back.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (action != null) b.onClick.AddListener(() => action());
            Fill(back, 0, -h/2f-1, w-5, 2, 0xd5847b);
            Paint(b, color);
            var label = Text(back, name, 0, 0, w-4, size);
            label.fontSizeMin = 10;
            return b;
        }

        static void Arrow(Transform parent, float x, float y, int angle)
        {
            var tip = Box(parent, "Arrow", x, y, 0, 0);
            tip.localRotation = Quaternion.Euler(0, 0, angle);
            for (int i = 0; i < 3; i++) Fill(tip, 0, 1-i*1.5f, 7-i*2, 1.5f, 0x793e40);
        }

        void Dismiss()
        {
            if (popup) { popup.gameObject.SetActive(false); Destroy(popup.gameObject); }
            popup = null;
            if (views) views.gameObject.SetActive(false);
        }

        RectTransform Drop(RectTransform parent, int x, int y, int width, int height)
        {
            Dismiss();
            popup = Box(parent, "Choices", 0, 0, 1800, 1200);
            var backdrop = popup.gameObject.AddComponent<Image>();
            backdrop.color = new Color(.22f,.09f,.1f,.13f);
            var close = popup.gameObject.AddComponent<Button>();
            close.targetGraphic = backdrop;
            close.transition = Selectable.Transition.None;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.onClick.AddListener(Dismiss);
            int half = (int)parent.rect.height/2 - 27 - height/2;
            var card = Box(popup, "Options", x, Mathf.Clamp(y-17-height/2, -half, half), width, height);
            card.gameObject.AddComponent<Image>().color = Colour(0xad6858);
            Fill(card, 0, 0, width-4, height-4, paper);
            return card;
        }

        void ListAt(RectTransform parent, int x, int y, int width, string[] entries, int selected, Action<int> choose)
        {
            int height = entries.Length*24+8;
            var card = Drop(parent, x, y, width, height);
            for (int i = 0; i < entries.Length; i++)
            {
                int n = i;
                Key(card, entries[i], 0, height/2-15-i*24, width-10, 21, selected == i ? gold : cream,
                    () => { Dismiss(); choose(n); }, 16);
            }
        }

        IEnumerator warming;

        IEnumerator WarmDesk(IEnumerator work)
        {
            yield return null;
            while (warming == work && work.MoveNext()) yield return null;
            if (warming == work) warming = null;
        }

        void FinishDesk()
        {
            while (warming != null && warming.MoveNext()) {}
            warming = null;
        }

        IEnumerator BuildDesk()
        {
            Skin(panel, 648, 386);
            var menu = Key(panel, "File", -269, 151, 44, 22, rose, FileMenu);
            Caption(menu).rectTransform.anchoredPosition = new Vector2(-5, 0);
            Arrow(menu.transform, 13, 0, 0);
            undo = Key(panel, "Undo", -229, 151, 28, 22, rose, () => History(-1), 13);
            redo = Key(panel, "Redo", -196, 151, 28, 22, rose, () => History(1), 13);
            Text(panel, "Wardrobe Editor", 0, 150, 232, 24);
            save = Key(panel, "Save pack", 226, 151, 69, 22, gold, Save);
            Key(panel, "X", 279, 151, 26, 22, rose, Close);
            Rule(panel, 128, 582);
            itemList = Key(panel, "Items", -204, 99, 174, 28, cream, PickItem);
            title = Caption(itemList);
            title.rectTransform.sizeDelta = new Vector2(128,24);
            title.rectTransform.anchoredPosition = new Vector2(6,0);
            thumbnail = Box(itemList.transform, "Item", -67, 0, 21, 21).gameObject.AddComponent<Image>();
            thumbnail.preserveAspect = true;
            thumbnail.raycastTarget = false;
            Arrow(itemList.transform, 75, 0, 0);

            stage = Box(panel, "Preview", 0, 0, 0, 0);
            var viewMenu = Key(stage, "View", -44, 99, 53, 22, cream, ViewMenu);
            Caption(viewMenu).rectTransform.anchoredPosition = new Vector2(-5,0);
            Arrow(viewMenu.transform, 17, 0, 0);
            less = Key(stage, "-", -1, 99, 24, 22, rose, () => ZoomBy(-1));
            zoomLabel = Caption(Key(stage, "Auto", 28, 99, 30, 22, peach, () => ZoomBy(0), 14));
            more = Key(stage, "+", 57, 99, 24, 22, rose, () => ZoomBy(1));
            Fill(stage, -111, -13, 358, 174, 0xe7a878);
            Fill(stage, -111, -13, 360, 169, 0xfff6cb);
            for (int i = 0; i < 4; i++)
            {
                int n = i, x = -243+i*88;
                if (i > 0) Fill(stage, x-44, -13, 1, 164, 0xf1cb97);
                var area = Box(stage, labels[i+1], x, -4, 87, 145);
                cards[i] = area.gameObject.AddComponent<Image>();
                var b = area.gameObject.AddComponent<Button>();
                b.targetGraphic = cards[i];
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => Face(n+1));
                area.gameObject.AddComponent<RectMask2D>();
                for (int j = 0; j < 10; j++)
                {
                    var image = Box(area, "Layer", 0, 0, 0, 0).gameObject.AddComponent<Image>();
                    image.raycastTarget = false;
                    layers[i,j] = image;
                }
                var name = Key(stage, labels[i+1], x, -85, 79, 18, 0xfff6cb, () => Face(n+1), 15);
                name.transform.GetChild(0).gameObject.SetActive(false);
                viewNames[i] = Caption(name);
            }
            Label(stage, "Preview", -291, -121, 48, 16);
            motion = Key(stage, "Idle", -209, -121, 60, 22, rose,
                () => ListAt(panel, -209, -121, 100, Motion.names, pose, ChangePose));
            Caption(motion).rectTransform.anchoredPosition = new Vector2(-6, 0);
            Arrow(motion.transform, 21, 0, 0);
            Key(stage, "<", -154, -121, 24, 22, cream, () => Step(-1));
            playLabel = Caption(Key(stage, "Play", -115, -121, 46, 22, rose, Toggle));
            Key(stage, ">", -76, -121, 24, 22, cream, () => Step(1));
            Text(stage, "Frame", -36, -121, 42, 15);
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                frameKeys[i] = Key(stage, (i+1).ToString(), -2+20*i, -121, 17, 18, paper, () => Step(n-frameNumber), 15);
            }
            fileName = Label(panel, "", -291, -153, 216, 14);
            status = Text(panel, "", 77, -153, 293, 14);
            Key(panel, "Check pack", 261, -151, 62, 18, cream, ValidatePack, 14);
            yield return null;
            Sidebars();
            yield return null;
            SetupFit();
            MakeTools();
            ChangePose(0);
        }

        void ViewMenu()
        {
            var card = Drop(panel, -52, 99, 144, 112);
            views.anchoredPosition = card.anchoredPosition;
            views.gameObject.SetActive(true);
            views.SetAsLastSibling();
        }
    }
}
