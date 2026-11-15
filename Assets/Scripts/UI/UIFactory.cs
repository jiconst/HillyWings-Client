using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HillyWings
{
    // UI 화면이 Canvas/TMP/Image 보일러플레이트를 각자 반복하지 않도록
    // 런타임 구성 헬퍼 소집합. 위치 지정은 의도적으로 옛 OnGUI
    // `new Rect(x, y, w, h)` 관례(좌상단 원점, y 아래로 증가)를 그대로 모방 —
    // 각 OnGUI 호출 지점 포팅이 레이아웃 재설계가 아니라 거의 기계적인
    // 치환에 가깝게 되도록.
    public static class UIFactory
    {
        private static Sprite whiteSprite;
        private static Sprite WhiteSprite
        {
            get
            {
                if (whiteSprite != null) return whiteSprite;
                var tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
                return whiteSprite;
            }
        }

        public static Canvas CreateCanvas(string name, int sortingOrder = 0)
        {
            var root = new GameObject(name, typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            root.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        // 순수 레이아웃 컨테이너용(그 자체는 안 그려지고, 안에 SetTopLeft/
        // SetTopLeftCentered로 절대좌표 배치되는 자식들을 담는 그룹).
        // CreateChild가 만드는 RectTransform은 새로 생성될 때 부모 중앙에
        // 고정 크기(기본값)로 놓이는데, 그 상태로 그냥 쓰면 자식들의
        // "화면 절대좌표" 계산 기준(부모 rect의 좌상단)이 실제 캔버스
        // 좌상단이 아니라 이 작은 기본 박스의 좌상단이 되어버려서 배치가
        // 완전히 틀어짐 — 반드시 StretchFull로 부모(보통 캔버스) 크기에
        // 맞춰 늘려야 함.
        public static RectTransform CreateFullStretchChild(Transform parent, string name)
        {
            var rt = CreateChild(parent, name);
            StretchFull(rt);
            return rt;
        }

        // 좌상단 원점, OnGUI의 `new Rect(x, y, w, h)`와 정확히 일치.
        public static void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // 중앙 피봇이지만 위치/크기는 좌상단 Rect처럼 — 기존 OnGUI에서 직접
        // 중앙 정렬했던 곳(예: Fever 배지 자체 중심 기준 펄싱, 제자리
        // 상승/페이드 토스트)에 사용.
        public static void SetTopLeftCentered(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }

        public static TextMeshProUGUI CreateText(Transform parent, string name, int fontSize, Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, FontStyles style = FontStyles.Normal)
        {
            var rt = CreateChild(parent, name);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = UIFontProvider.Get();
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = align;
            text.fontStyle = style;
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }

        public static Image CreatePanel(Transform parent, string name, Color color)
        {
            var rt = CreateChild(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image CreateImage(Transform parent, string name, Sprite sprite)
        {
            var rt = CreateChild(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static Button CreateButton(Transform parent, string name, string label, int fontSize, Color labelColor, out TextMeshProUGUI text)
        {
            var rt = CreateChild(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = new Color(1f, 1f, 1f, 0.9f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            text = CreateText(rt, "Label", fontSize, labelColor, TextAlignmentOptions.Center, FontStyles.Bold);
            text.text = label;
            StretchFull((RectTransform)text.transform);

            return btn;
        }

        // 최소한의 런타임 TMP_InputField: 배경 Image + 실제 입력이 들어가는
        // TMP_Text를 담는 마스크된 "Text Area". 이것이 표준 TMP_InputField 계층
        // (에디터의 "Create > UI > Input Field - TextMeshPro"도 같은 구조 생성) —
        // 여기서는 모든 것이 코드 주도이므로 수작업으로 조립.
        public static TMP_InputField CreateInputField(Transform parent, string name, int fontSize, Color textColor, int characterLimit = 0, bool password = false)
        {
            var rt = CreateChild(parent, name);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = WhiteSprite;
            bg.color = new Color(1f, 1f, 1f, 0.9f);

            var textAreaRt = CreateChild(rt, "Text Area");
            textAreaRt.gameObject.AddComponent<RectMask2D>();
            StretchFull(textAreaRt);
            textAreaRt.offsetMin = new Vector2(8f, 4f);
            textAreaRt.offsetMax = new Vector2(-8f, -4f);

            var textComponent = CreateText(textAreaRt, "Text", fontSize, textColor, TextAlignmentOptions.MidlineLeft);
            StretchFull((RectTransform)textComponent.transform);

            var inputField = rt.gameObject.AddComponent<TMP_InputField>();
            inputField.targetGraphic = bg;
            inputField.textViewport = textAreaRt;
            inputField.textComponent = textComponent;
            inputField.lineType = TMP_InputField.LineType.SingleLine;
            if (characterLimit > 0) inputField.characterLimit = characterLimit;
            if (password)
            {
                inputField.contentType = TMP_InputField.ContentType.Password;
                inputField.inputType = TMP_InputField.InputType.Password;
                inputField.ForceLabelUpdate();
            }

            return inputField;
        }

        // 볼륨 슬라이더용 최소 구성 UGUI Slider. 배경 + Fill Area(Fill) +
        // Handle Slide Area(Handle) 구조는 Editor의 "Create > UI > Slider"가
        // 만드는 것과 동일한 형태 — Slider 컴포넌트가 value에 따라 fillRect의
        // anchorMax.x와 handleRect의 위치를 알아서 갱신해 줌. 0~1 범위 고정
        // (볼륨 용도라 그 외 범위 필요 없음).
        public static Slider CreateSlider(Transform parent, string name, float value)
        {
            var rt = CreateChild(parent, name);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = WhiteSprite;
            bg.color = new Color(1f, 1f, 1f, 0.25f);

            var fillAreaRt = CreateChild(rt, "FillArea");
            fillAreaRt.anchorMin = new Vector2(0f, 0f);
            fillAreaRt.anchorMax = new Vector2(1f, 1f);
            fillAreaRt.offsetMin = new Vector2(5f, 0f);
            fillAreaRt.offsetMax = new Vector2(-5f, 0f);

            var fillRt = CreateChild(fillAreaRt, "Fill");
            var fillImg = fillRt.gameObject.AddComponent<Image>();
            fillImg.sprite = WhiteSprite;
            fillImg.color = new Color(1f, 0.7f, 0.3f, 1f);
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.sizeDelta = new Vector2(10f, 0f);

            var handleAreaRt = CreateChild(rt, "HandleSlideArea");
            handleAreaRt.anchorMin = new Vector2(0f, 0f);
            handleAreaRt.anchorMax = new Vector2(1f, 1f);
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            var handleRt = CreateChild(handleAreaRt, "Handle");
            var handleImg = handleRt.gameObject.AddComponent<Image>();
            handleImg.sprite = WhiteSprite;
            handleImg.color = Color.white;
            handleRt.sizeDelta = new Vector2(18f, 18f);

            var slider = rt.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handleImg;
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;

            return slider;
        }
    }
}
