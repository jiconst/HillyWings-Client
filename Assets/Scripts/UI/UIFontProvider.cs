using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace HillyWings
{
    // 런타임 UI 텍스트는 한글 글리프 커버리지("병아리", "해가 졌어요",
    // "다시하기", ...)가 필요하지만, TextMeshPro 기본 폰트(LiberationSans SDF)는
    // 라틴 전용. 대신 런타임에 한글 가능 TMP_FontAsset을 동적 아틀라스로 빌드,
    // 모든 UI 텍스트 컴포넌트에 명시적으로 할당(UIFactory.CreateText) —
    // TMP_Settings.defaultFontAsset(라틴 전용)은 실제로 렌더링되지 않음.
    //
    // 중요 — 위에도 불구하고 "Import TMP Essential Resources"는 한 번 필요함:
    // TMP_FontAsset.CreateFontAssetInstance()가 어떤 폰트 생성 오버로드를 쓰든,
    // defaultFontAsset을 실제로 쓰든 안 쓰든 무관하게 관련 없는 내부 처리
    // (예: clearDynamicDataOnBuild)를 위해 TMP_Settings.instance를 무조건 읽음.
    // TMP_Settings.instance는 Resources.Load<TMP_Settings>("TMP Settings") 조회로,
    // 에셋이 없으면 코드 측 폴백 없이 계속 null — TMP 내부 전체에서 가드 없는
    // TMP_Settings.instance.xxx 접근이 NRE를 발생시킴. 유일한 해결책은
    // Window > TextMeshPro > Import TMP Essential Resources
    // (Assets/TextMesh Pro/Resources/TMP Settings.asset 생성), 이 프로젝트의
    // 일반적인 "에디터 수동 설정 없음" 규칙에 대한 명시적 예외로 여기 문서화 —
    // CLAUDE.md 참고. 임포트가 추가하는 Liberation Sans 폰트 에셋은 우리 코드에서
    // 한 번도 참조되지 않음(항상 직접 폰트를 명시적으로 전달)이라 한글 렌더링에
    // 영향 없음.
    //
    // 버그 수정: 이 파일 첫 버전은 Font.CreateDynamicFontFromOSFont(...)로
    // 소스 Font를 만들어 TMP_FontAsset.CreateFontAsset(Font, ...)에 넘겼음.
    // 그럴듯해 보이지만 실제로 동작 안 함 — CreateFontAsset(Font)는
    // FontEngine.LoadFontFace(font, ...)를 호출하는데, 이는 실제 임베드된
    // 글리프 외곽선 데이터("Include Font Data")가 있는 폰트가 필요함.
    // CreateDynamicFontFromOSFont로 만든 Font는 레거시 동적 폰트 텍스트 렌더링용
    // OS 레벨 이름 참조만 있고 그 데이터가 없어서 LoadFontFace가 조용히 실패
    // (예외 없이 Debug.LogWarning만), CreateFontAsset이 null 반환 — 한 줄 뒤 NRE.
    // 수정: Font 객체를 거치지 않고 경로를 FontEngine에 직접 넘기는 파일 경로
    // 오버로드(TMP_FontAsset.CreateFontAsset(string path, ...)) 사용.
    //
    // 위험/TODO: 아래 경로들은 macOS 시스템 폰트 위치(이 프로젝트의 개발 OS) —
    // 작성 시 개발 머신에서 `ls`로 존재 확인했지만, 그건 그 한 머신 기준이고
    // 모든 Mac/OS 버전을 보장하지 않으며 나중 Android/iOS 기기 빌드에는
    // 확실히 맞지 않음. 다른 기기에서 한글 텍스트가 없거나 두부로 나오면
    // 해당 OS의 폰트 경로를 여기에 먼저 추가할 것.
    public static class UIFontProvider
    {
        // StreamingAssets에 번들된 폰트 파일명 목록 (한글 지원 TTF/TTC)
        // Assets/StreamingAssets/Fonts/ 에 파일을 추가하면 자동으로 탐색됨
        private static readonly string[] BundledFontNames =
        {
            "NanumGothic-Bold.ttf",
        };

        // macOS 시스템 폰트 후보 (에디터 및 macOS 빌드용)
        private static readonly (string path, int faceIndex)[] MacFontCandidates =
        {
            ("/System/Library/Fonts/AppleSDGothicNeo.ttc", 0),
            ("/System/Library/Fonts/Supplemental/AppleGothic.ttf", 0),
        };

        // 프로젝트에 번들된 LiberationSans 경로 (최후 폴백 — 한글 불가, NRE 방지용)
        private const string LiberationSansPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";

        // ▶ ↺ ⌂ 등 심볼 문자를 커버하는 폰트 후보 (macOS)
        private static readonly (string path, int faceIndex)[] SymbolFontCandidates =
        {
            ("/System/Library/Fonts/Apple Symbols.ttf", 0),
            ("/System/Library/Fonts/Supplemental/Arial Unicode.ttf", 0),
        };

        private static TMP_FontAsset cached;
        private static TMP_FontAsset cachedSymbol;

        // ▶ ↺ ⌂ 등 특수 심볼 전용 폰트 — 한글 불필요한 아이콘 버튼에만 사용
        public static TMP_FontAsset GetSymbol()
        {
            if (cachedSymbol != null) return cachedSymbol;

            foreach (var (path, faceIndex) in SymbolFontCandidates)
            {
                if (!File.Exists(path)) continue;
                var asset = TMP_FontAsset.CreateFontAsset(path, faceIndex, 64, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                if (asset != null)
                {
                    asset.name = "Runtime Symbol SDF";
                    cachedSymbol = asset;
                    return cachedSymbol;
                }
            }

            // 심볼 폰트 없으면 기본 폰트 폴백 (경고 대신 □가 나올 수 있음)
            cachedSymbol = Get();
            return cachedSymbol;
        }

        public static TMP_FontAsset Get()
        {
            if (cached != null) return cached;

            // 1순위: StreamingAssets 번들 폰트 (iOS/Android/모든 플랫폼 공통)
            var streamingFontsDir = Path.Combine(Application.streamingAssetsPath, "Fonts");
            foreach (var name in BundledFontNames)
            {
                var path = Path.Combine(streamingFontsDir, name);
                if (!File.Exists(path)) continue;
                var asset = TMP_FontAsset.CreateFontAsset(path, 0, 64, 9, GlyphRenderMode.SDFAA, 2048, 2048);
                if (asset != null)
                {
                    asset.name = "Runtime Korean SDF";
                    cached = asset;
                    return cached;
                }
            }

            // 2순위: macOS 시스템 폰트 (에디터 / macOS 빌드)
            foreach (var (path, faceIndex) in MacFontCandidates)
            {
                if (!File.Exists(path)) continue;
                var asset = TMP_FontAsset.CreateFontAsset(path, faceIndex, 64, 9, GlyphRenderMode.SDFAA, 2048, 2048);
                if (asset != null)
                {
                    asset.name = "Runtime Korean SDF";
                    cached = asset;
                    return cached;
                }
            }

            // 3순위: 프로젝트 번들 LiberationSans (한글 불가, 최후 NRE 방지 폴백)
            Debug.LogError(
                "UIFontProvider: 한글 폰트를 찾지 못했습니다.\n" +
                "Assets/StreamingAssets/Fonts/NanumGothic.ttf 를 추가하면 한글이 정상 표시됩니다.\n" +
                "현재는 Latin 전용 폰트(LiberationSans)로 폴백합니다 — 한글이 □로 표시됩니다.");

            if (File.Exists(LiberationSansPath))
            {
                var asset = TMP_FontAsset.CreateFontAsset(LiberationSansPath, 0, 64, 9, GlyphRenderMode.SDFAA, 2048, 2048);
                if (asset != null)
                {
                    asset.name = "Runtime Fallback SDF (Latin only)";
                    cached = asset;
                    return cached;
                }
            }

            // 최후의 최후: TMP 기본 폰트 에셋 사용 (NRE 방지)
            cached = TMP_Settings.defaultFontAsset;
            Debug.LogError("UIFontProvider: 모든 폰트 후보 실패. TMP 기본 폰트를 사용합니다.");
            return cached;
        }
    }
}
