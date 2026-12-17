using UnityEngine;

namespace HillyWings
{
    // 새를 항상 카메라 시야 안에 유지 — 현재 높이에 필요한 만큼만 줌아웃하고
    // 하강 시 부드럽게 줌인. 카메라 transform.position.x는 절대 이동하지 않음
    // (프로젝트의 스크롤링 월드 아키텍처 고정 원칙) — 단 Y는 이제 줌아웃에 따라
    // 위로 올라감(아래 skyBias 참조). 어떤 줌 레벨에서도 지형/코인/구름 생성이
    // 올바르게 동작하는 방법은 ScreenSpace.LeftEdgeCanvasX/RightEdgeCanvasX 참조.
    // TerrainGenerator/BackgroundHillGenerator의 fill-bottom 경계도 카메라 현재
    // Y를 읽음(해당 bottomY 주석 참조).
    //
    // 이전 버전("최대 15% 줌아웃" 고정 상한, 원본 스펙 수치)을 대체 — 그 상한으로는
    // 충분히 강한 발사에서 새가 화면 밖으로 사라질 수 있었음. 더 줌아웃하는 것보다
    // 나쁜 상황이므로 상한 제거. 물리 버그로 비정상적인 높이가 나왔을 때를 대비한
    // 안전 상한만 남겨둠.
    //
    // Sky Flight(섬 전환 비행)를 위한 특별 처리 코드가
    // 의도적으로 없음 — 이전 버전은 버프 활성 중 orthographicSize를 강제로
    // 고정 배수로 만들었는데, 이게 새의 실제 위치와 분리된 인위적인 카메라 트릭처럼
    // 읽혔음("줌 인/줌 아웃 동작이 이상해졌어" 피드백: 시작/종료 시 갑작스러운 전환).
    // 이제 BirdPhysics.StartSkyFlight가 실제로 높고 부드럽게 물리 시뮬레이션되는
    // 포물선으로 새를 띄우므로, 여기서 아래 일반 높이 기반 공식이 다른 고고도 비행과
    // 똑같이 줌아웃 — 하나의 공식이 새의 실제 위치로 항상 구동되어 줌인/아웃이
    // 모든 경우에 부드럽고 "자연스러운"(피드백 표현) 상태 유지.
    public class CameraZoom : MonoBehaviour
    {
        [SerializeField] private float margin = 60f; // 새가 경계에 딱 붙지 않게 월드 유닛 여백, zoomStartFraction 초과 시 적용
        [SerializeField] private float heightMultiplier = 1.6f; // 추가 줌아웃 여유, 시작 임계 초과분에 비례(피드백으로 "딱 맞게만"에서 상향 조정)
        [SerializeField, Range(0f, 1f)] private float zoomStartFraction = 0.85f; // 이 비율(baseOrthoSize 대비) 이하에서는 줌 없음 — 피드백: 거의 모든 홉에서 줌아웃이 걸렸음; 높여서 진짜 고고도 비행에만 반응하도록
        [SerializeField] private float maxOrthoSizeMultiplier = 4f; // 안전 상한, 일반 게임플레이 한계가 아님 — Sky Flight 최고 높이(현재 튜닝 기준 ~3x baseOrthoSize)도 여유 있게 커버, BirdPhysics.SkyFlightGravity 참조
        [SerializeField, Range(0f, 1f)] private float skyBias = 0.7f; // 줌아웃 여분 공간 중 위(하늘)로 가는 비율(LateUpdate 주석 참조) — 피드백: 대칭 줌이 "부자연스럽다", 언덕은 작아지고 하늘이 열려야 한다
        [SerializeField] private float zoomOutSmoothTime = 0.12f; // 일반 발사 시 줌아웃 반응 속도
        [SerializeField] private float zoomOutSmoothTimeSkyFlight = 0.03f; // Sky Flight 오브 버프 중: 초기 급등하는 속도에 즉각 따라가도록 훨씬 빠르게
        [SerializeField] private float zoomInSmoothTime = 0.35f; // 기준으로 복귀 시 더 느리고 부드럽게

        // 설정 화면 스크롤 전환 중 StartScreen이 채우는 카메라 Y 오프셋(월드 유닛).
        // CameraZoom의 skyBias 계산 위에 더해져 게임 오브젝트들도 같이 이동하게 함.
        public float transitionCameraYOffset = 0f;

        private Camera cam;
        private BirdController bird;
        private float baseOrthoSize;
        private float velocity;

        // 최대 줌 아웃 시 화면 상단 canvas Y — BirdPhysics 천장으로 사용
        // canvas space: Y=0이 기준 뷰 상단, 위로 갈수록 음수
        public float MaxZoomCeilingCanvasY { get; private set; }

        public void Configure(Camera camera, BirdController birdRef)
        {
            cam = camera;
            bird = birdRef;
            baseOrthoSize = camera.orthographicSize;

            // 최대 줌 아웃(maxOrthoSizeMultiplier) + skyBias 적용 시 화면 상단 계산
            float maxOrtho  = baseOrthoSize * maxOrthoSizeMultiplier;
            float maxCamY   = (maxOrtho - baseOrthoSize) * skyBias;
            float maxWorldTop = maxCamY + maxOrtho;
            float viewH     = baseOrthoSize * 2f;
            MaxZoomCeilingCanvasY = viewH * 0.5f - maxWorldTop + 40f; // 여백 40px
        }

        private void LateUpdate()
        {
            if (cam == null || bird == null) return;

            // 기준 줌에서 카메라의 수직 뷰는 Y=0 주변 [-orthographicSize, +orthographicSize].
            // zoomStartFraction * baseOrthoSize 이하에서는 줌 전혀 없음 —
            // 일반 홉/발사에는 반응하지 않음. 새가 임계에 가까워지거나 초과할 때만
            // 카메라가 당겨지기 시작, heightMultiplier와 평면 margin으로 스케일.
            float birdY = Mathf.Abs(bird.transform.position.y);
            float zoomStartHeight = baseOrthoSize * zoomStartFraction;
            float excess = birdY - zoomStartHeight;
            float neededHalfHeight = excess <= 0f ? baseOrthoSize : baseOrthoSize + excess * heightMultiplier + margin;
            float targetSize = Mathf.Min(neededHalfHeight, baseOrthoSize * maxOrthoSizeMultiplier);

            float smoothTime = targetSize > cam.orthographicSize
                ? (bird.IsSkyFlightActive ? zoomOutSmoothTimeSkyFlight : zoomOutSmoothTime)
                : zoomInSmoothTime;
            cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, targetSize, ref velocity, smoothTime);

            // 순수 대칭 줌아웃(카메라 Y 고정 0)은 여분 노출 공간을 위(하늘)/아래(채움)에
            // 50:50으로 나눔 — "더 줌아웃된" 느낌의 절반이 열린 하늘 대신 언덕 아래
            // 빈 공간에 쓰여서 부자연스럽게 보임. 카메라를 skyBias * (기준 초과 줌량)만큼
            // 위로 올려 하늘 쪽으로 편향 — 언덕이 화면 하단 좁은 띠를 차지하게 되어
            // 실제로 더 높이 나는 것처럼 보임. skyBias=0은 기존 중앙 동작 재현,
            // skyBias=1은 하단 경계를 기준에 고정하고 여분을 전부 위로.
            float extra = Mathf.Max(0f, cam.orthographicSize - baseOrthoSize);
            var pos = cam.transform.position;
            pos.y = extra * skyBias + transitionCameraYOffset; // 설정 화면 스크롤 전환 오프셋
            cam.transform.position = pos;
        }
    }
}
