using System;
using UnityEngine;

namespace HillyWings
{
    // BirdPhysics를 조율: 매 FixedUpdate마다 입력/dt/scrollX를 전달하고,
    // 공유 월드 스크롤을 전진시키며, canvas-space 결과를 ScreenSpace를 통해
    // 이 Transform에 적용. 새의 화면 X 위치는 고정(참조: bird.startX = W*0.28) —
    // 월드가 스크롤하고 새는 고정이라 카메라가 움직일 필요 없음.
    //
    // GameManager.State == Playing일 때만 시뮬레이션(Start/DayOver 화면에서는
    // 가만히 있음, 원본의 idle 렌더와 동일). OnRunStart마다 새 GroundSampler에
    // 맞춰 BirdPhysics를 재구성 — GameManager가 런마다 새 지형 시드를 생성함.
    public class BirdController : MonoBehaviour
    {
        [SerializeField] private float radius = 15f;
        [SerializeField] private float startXFraction = 0.5f;
        private float pendingSkyFlightCeilingY = 60f; // physics 생성 전 호출 대비 임시 저장
        // Sky Flight 중 거리 점수 비율 — 공중에 떠 있는 동안 HUD 점수가 멈춰 보이는 현상 방지
        [SerializeField] private float skyFlightScoreRate = 0.03f;
        // Tiny Wings 방식: 이동 거리 자체에서 항상 소량의 점수가 쌓임 (Great Slide / 픽업 이벤트와 별개)
        // baseSpeed(360) 기준 초당 ~18pt — 점수 스케일 ×10 적용, HUD 숫자를 살아있게 유지
        [SerializeField] private float distanceScoreRate = 0.05f;

        public event Action OnGreatSlideLanding;
        public event Action OnMissedLanding;
        public event Action OnLaunch; // 이 프레임에 지면→공중 전환; 점프 SFX 구동
        // 섬 전환 비행 시작·종료 — IslandFlightController 와 DayCycle 이 구독
        public event Action OnIslandFlightEnd;

        public bool OnGround => physics.OnGround;
        public bool Airborne => physics.Airborne;
        public bool IsDiving => physics.IsDiving;
        public float Speed => physics.Speed;
        public float Radius => radius;
        // Canvas 좌표계 위치 — 다른 시스템(Collectibles)이 Transform.position에서
        // ScreenSpace 변환을 역으로 계산하지 않고 새와의 근접 판정에 직접 사용.
        public float CanvasX => physics.CanvasX;
        public float CanvasY => physics.CanvasY;
        // 새 바로 아래 지면 위에서 공중에 있을 때 양수; 지면 접촉 시 0(또는 충돌 스냅 중 음수). CameraZoom 구동.
        public float HeightAboveGround { get; private set; }
        // 이번 런에서 공중에 있던 누적 시간 — HUD의 "airtime:" 출력.
        public float TotalAirborneTime { get; private set; }
        // Sky Flight 오브 버프 활성 여부 -- CameraZoom이 빠른 줌아웃 전환에 사용.
        public bool IsSkyFlightActive => physics.IsSkyFlightActive;
        // 섬 전환 비행 활성 여부
        public bool IsIslandFlightActive { get; private set; }
        // 섬 전환 비행이 끝날 때 DayCycle 되감기에 쓸 비행 지속 시간 기록
        private float islandFlightDuration;

        private BirdPhysics physics;
        private Camera cam;
        private BirdCollection collection;

        public void Configure(Camera camera)
        {
            cam = camera;
        }

        // BirdCollection이 생기면(M6) 연결 — 이후 모든 ResetForNewRun에서
        // StartSpeedBonus Perk를 적용.
        public void SetCollection(BirdCollection collectionRef)
        {
            collection = collectionRef;
        }

        private void Start()
        {
            var gm = GameManager.Instance;
            gm.OnIslandAdvanced += HandleIslandAdvanced;
            gm.OnRunStart += ResetForNewRun;
            ResetForNewRun();
        }

        private void OnDestroy()
        {
            if (GameManager.Instance == null) return;
            GameManager.Instance.OnIslandAdvanced -= HandleIslandAdvanced;
            GameManager.Instance.OnRunStart -= ResetForNewRun;
        }

        private void ResetForNewRun()
        {
            var gm = GameManager.Instance;
            float width = ScreenSpace.ViewWidth(gm.ViewHeight, cam.aspect);
            float canvasStartX = width * startXFraction;

            physics = new BirdPhysics(canvasStartX, radius, gm.Ground);
            physics.SkyFlightCeilingY = pendingSkyFlightCeilingY;
            physics.Reset(gm.ScrollX);
            TotalAirborneTime    = 0f;
            IsIslandFlightActive = false;

            // 출발 시 둥지에서 살짝 튀어오르는 연출 — GravAir(1400) 기준 약 0.5초 체공, 최고 44유닛 상승.
            // 착지는 streak=0·fever 비활성 상태라 Miss 판정이 발생해도 HUD 토스트가 뜨지 않아 무해.
            physics.AddVerticalBoost(-350f);

            if (collection != null && collection.SelectedBird.Perk == PerkType.StartSpeedBonus)
                physics.AddSpeed(collection.SelectedBird.PerkValue);

            ApplyTransform();
        }

        // 참조: 섬 점프 시 speed += 120.
        private void HandleIslandAdvanced(int island) => physics.AddSpeed(120f);

        // 스피드 코인 픽업(M3)이 사용: 참조값 +260.
        public void AddSpeedBoost(float amount) => physics.AddSpeed(amount);

        // CameraZoom.Configure() 직후 GameBootstrapper에서 한 번 호출 — 최대 줌 천장 고정
        // physics는 첫 BeginRun() 이후에 생성되므로 필드에 저장했다가 physics 생성 시 적용
        public void SetSkyFlightCeiling(float canvasY)
        {
            pendingSkyFlightCeilingY = canvasY;
            if (physics != null) physics.SkyFlightCeilingY = canvasY;
        }

        // 섬 전환 비행에서 내부적으로 사용 — duration초 동안 실제 물리 시뮬레이션 비행.
        public void StartSkyFlight(float duration, float launchScale = 1f) => physics.StartSkyFlight(duration, launchScale);

        // 섬 전환 비행: 더 긴 체공 + IsIslandFlightActive 플래그.
        // 비행 종료 시 OnIslandFlightEnd 발화 → DayCycle 되감기.
        public void StartIslandFlight(float duration)
        {
            IsIslandFlightActive = true;
            islandFlightDuration = duration;
            physics.StartSkyFlight(duration);
        }

        // 풍선 터트리기: 순간 상방 충격
        public void AddVerticalBoost(float yVelocityDelta) => physics.AddVerticalBoost(yVelocityDelta);

        private void FixedUpdate()
        {
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) return;

            float dt = Time.fixedDeltaTime;
            bool holding = InputService.IsPointerHeld();
            float scrollXBeforeAdvance = gm.ScrollX;

            physics.Step(dt, scrollXBeforeAdvance, holding);
            gm.AdvanceScroll(physics.Speed * dt);

            if (physics.Airborne) TotalAirborneTime += dt;

            // Tiny Wings 방식 거리 점수: 이동 거리에 비례해 항상 소량씩 점수가 쌓임.
            // Sky Flight 중에는 추가 배율(skyFlightScoreRate)을 더해서 하늘 비행의 시각적 보상감을 강조.
            float baseDist = physics.Speed * dt;
            ScoreManager.Instance.AddScore(baseDist * distanceScoreRate);
            if (physics.IsSkyFlightActive)
                ScoreManager.Instance.AddScore(baseDist * skyFlightScoreRate);

            // 섬 전환 비행 종료 감지: 스카이플라이트가 끝나면 플래그 해제 + 이벤트
            if (IsIslandFlightActive && !physics.IsSkyFlightActive)
            {
                IsIslandFlightActive = false;
                OnIslandFlightEnd?.Invoke();
            }

            if (physics.JustLandedGreatSlide) OnGreatSlideLanding?.Invoke();
            if (physics.JustLandedMiss) OnMissedLanding?.Invoke();
            if (physics.JustLaunched)
            {
                OnLaunch?.Invoke();

                // 섬 전환 발사 감지: 다음 경계 2000유닛 이내에서 발사하면 섬 전환 비행 자동 시작.
                // SkyFlight 중력(220)으로 화면 중앙 약간 위(피크 Y≈300)에서 완만한 포물선,
                // 비행 거리 ~4300유닛으로 다음 섬 초반에 착지한다.
                if (!IsIslandFlightActive && !physics.IsSkyFlightActive
                    && gm.IslandRemainingDistance < 2000f)
                {
                    StartIslandFlight(3.75f);
                }
            }

            // physics.Step()이 사용한 것과 동일한 scrollX 사용 — physics.CanvasY는
            // AdvanceScroll 이후 이동된 gm.ScrollX가 아닌 그 x에 대응함.
            float worldBirdX = scrollXBeforeAdvance + physics.CanvasX;
            HeightAboveGround = gm.Ground.GroundY(worldBirdX) - physics.CanvasY;

            ApplyTransform();
        }

        private void ApplyTransform()
        {
            var gm = GameManager.Instance;
            float canvasY = physics.CanvasY;
            // Start 화면: 둥지(바구니) 꼭대기에 앉은 연출.
            // 둥지 스프라이트 높이=40유닛(NestObject.BuildNestSprite pivot=(0.5,0)) + 반지름만큼 위로.
            if (gm.State == GameState.Start)
                canvasY = gm.Ground.GroundY(gm.ScrollX + physics.CanvasX) - 40f - radius;
            float localX = ScreenSpace.ToWorldX(physics.CanvasX, gm.ViewHeight, cam.aspect);
            float localY = ScreenSpace.ToWorldY(canvasY, gm.ViewHeight);
            transform.position = new Vector3(localX, localY, 0f);
            // canvas-space rotation is mirrored under the y-flip -> negate.
            transform.rotation = Quaternion.Euler(0f, 0f, -physics.Angle * Mathf.Rad2Deg);
        }
    }
}
