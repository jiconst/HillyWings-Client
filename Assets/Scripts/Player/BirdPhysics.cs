using UnityEngine;

namespace HillyWings
{
    // 순수 물리 상태 + 스텝 함수, hilly-wings.html의 update() 새 섹션에서
    // 1:1 이식(동일 상수, 동일 연산 순서). canvas-space(y가 아래로 증가)로
    // 동작하여 원본과 직접 비교 가능. MonoBehaviour/Transform 결합 없음 —
    // BirdController가 ScreenSpace를 통해 결과를 Transform에 적용.
    //
    // 정적 함수 대신 단일 공유 GroundSampler 인스턴스(GameManager.Ground)를 조회 —
    // 지형이 이제 상태/랜덤이므로, 물리는 TerrainGenerator가 그리는 것과 정확히
    // 같은 인스턴스를 읽어야 함. 다르면 화면 지형과 물리 접촉점이 어긋남.
    public class BirdPhysics
    {
        public const float GravAir = 1500f;
        public const float GravHold = 3400f;
        public const float SpeedBase = 360f;
        public const float SpeedMax = 980f;
        public const float SpeedMin = 300f;
        public const float DiveAccel = 520f;

        // Sky Flight 오브 버프(Collectibles/SkyOrbSpawner.cs): 카메라 트릭 대신
        // 실제 물리 시뮬레이션 비행 — 줌이 새의 실제 높이를 자연스럽게 따름(StartSkyFlight 참조).
        // GravAir의 ~15% — 보통 1초 미만 홉 대신 몇 초 동안 떠 있을 만큼 가벼운 중력.
        public const float SkyFlightGravity = 220f;

        // 플레이테스트 피드백으로 원본(0.06 / -0.10 / 0.9)에서 완화 — Great Slide(및
        // 3연속 스트릭) 달성이 정밀한 타이밍에 너무 의존적이었음. 더 완만한 내리막에서도
        // 다이브로 인정하고, 더 일찍/더 적은 속도에서도 발사해서 착지 성공이 더 관대해짐.
        public const float DownhillSlopeThreshold = 0.04f;
        public const float LaunchSlopeThreshold = -0.07f;
        public const float LaunchSpeedFactor = 0.75f;
        // "많이 튕기지 않았으면" 피드백으로 1.25→0.8 시도했다가
        // "게임이 너무 쉬워졌다" 피드백으로 원래 값(1.25)으로 복원.
        public const float LaunchVelocityFactor = 1.25f;

        // 급경사 오르막 페널티 — 경사가 이 값보다 가파른 오르막에서 추가 감속.
        // 뾰족한 언덕은 충분한 속도 없이 접근하면 바운스를 반복하며 힘겹게 넘게 됨.
        // 유저가 급경사 언덕을 사전에 인지하고 피하거나 속도를 충분히 확보하도록 유도.
        public const float UphillSlopeThreshold = 0.18f;
        public const float UphillDecelRate = 300f;

        // 공중 다이브: 비행 중 클릭 시 즉각 아래 방향으로 전환하는 속도 충격값.
        // canvas-y는 아래 방향이 양수 — 이 값이 클수록 더 가파른 각도로 내려옴.
        public const float AirDiveVelocity = 380f;

        // 완화된 발사 임계값으로 인해 거의 평평한 언덕 꼭대기에서 짧은 의도치 않은
        // 미세 뜀(곡률만으로 몇 프레임 Airborne)이 발생 가능. 모든 블립을 실패로
        // 판정하면 스트릭이 계속 리셋됨. 이보다 짧은 비행은 판정 완전히 무시 —
        // holdWasDownhill은 그대로 유지되어 진짜 진행 중인 다이브가 지형 흔들림으로
        // 패널티를 받지 않음.
        public const float MinAirborneTimeForJudging = 0.15f;

        // 점프 후 오르막 착지 임계값: 이 값보다 가파른 오르막에 착지하면 SpeedMin으로 즉시 감속.
        // 플레이어가 타이밍을 놓치고 올라가는 언덕에 그냥 떨어졌을 때 명확한 패널티를 줌.
        public const float LandingUphillThreshold = 0.03f;

        public float CanvasX { get; }
        public float CanvasY { get; private set; }
        public float VerticalVelocity { get; private set; }
        public float Speed { get; private set; } = SpeedBase;
        public bool OnGround { get; private set; }
        public bool Airborne { get; private set; }
        public float Angle { get; private set; }
        public bool IsDiving { get; private set; }

        // Step() 호출 한 번에만 true: 올바른 내리막 다이브로 시작한 비행이
        // 착지한 프레임 (== Great Slide, holdWasDownhill 참조).
        // 잘못된 착지(JustLandedMiss)는 스트릭을 초기화함.
        public bool JustLandedGreatSlide { get; private set; }
        public bool JustLandedMiss { get; private set; }
        // Step() 호출 한 번에만 true: 이 프레임에 지면 → 공중 전환
        // (오르막 정점에서 명시적 발사, 또는 "지형이 중력보다 빠르게 휘어진"
        // 암묵적 경우 모두 포함). 점프 SFX를 구동함.
        public bool JustLaunched { get; private set; }

        private readonly float radius;
        private readonly GroundSampler ground;
        private bool holdWasDownhill;
        private float airborneTime;
        private float skyFlightTimeRemaining;
        // 이전 프레임 holding 상태 — 공중에서 첫 클릭(press) 순간만 감지하기 위함
        private bool prevHolding;

        // 비행 중 BirdController의 연속 이동거리 점수 트리클을 구동
        // (BirdController.FixedUpdate 참조) — 없으면 점수가 착지/픽업 이벤트에서만
        // 증가하는데, 구름 위에 있는 동안엔 그 이벤트가 하나도 발생하지 않아서
        // 버프 내내 점수가 멈춘 것처럼 보였음("녹색 공을 먹었을때도 지속적으로
        // 측정이 되는 버전으로" 피드백).
        public bool IsSkyFlightActive => skyFlightTimeRemaining > 0f;

        public BirdPhysics(float canvasStartX, float radiusValue, GroundSampler groundSampler)
        {
            CanvasX = canvasStartX;
            radius = radiusValue;
            ground = groundSampler;
        }

        // 섬 점프 킥(+120, M2)과 스피드 코인 픽업(M3)이 공유.
        public void AddSpeed(float amount)
        {
            Speed = Mathf.Min(SpeedMax, Speed + amount);
        }

        // 풍선 터트리기 등 순간 상방 힘 — canvas-y는 아래 방향이므로 음수가 위쪽.
        // 지상에 있으면 강제로 공중으로 띄운다.
        public void AddVerticalBoost(float yVelocityDelta)
        {
            VerticalVelocity += yVelocityDelta;
            if (OnGround)
            {
                OnGround = false;
                Airborne = true;
            }
        }

        // Sky Flight 오브: 카메라를 강제 줌아웃하는 대신 실제 물리 시뮬레이션 비행 시작.
        // Step()의 아래 중력 오버라이드 참조. 이미 비행 중이면 발사 킥을 적용하지 않음
        // (두 번째 오브를 비행 중 먹으면 Mathf.Max로 타이머만 연장, 속도를 다시 건드려
        // 궤도를 급격히 꺾지 않음).
        //
        // v0 = -g*duration/2 는 SkyFlightGravity 아래에서 duration이 지났을 때 대략
        // 같은 높이로 돌아오는 대칭 탄도 포물선의 발사 속도 — 전반 상승, 꼭대기 부근
        // 활강, 후반 하강, 전부 Step()이 쓰는 같은 적분기를 통해서라서 스크립팅된
        // 호버가 아니라 실제로 나는 것처럼 보임.
        // launchScale: 초기 위쪽 속도 배율. 1.0 = 대칭 포물선(duration/2 에 최고점).
        // 0.5~0.7 범위로 줄이면 같은 duration 동안 체공하되 최고 높이가 낮아짐.
        public void StartSkyFlight(float duration, float launchScale = 1f)
        {
            if (skyFlightTimeRemaining <= 0f)
                VerticalVelocity = -SkyFlightGravity * duration * 0.5f * launchScale;

            skyFlightTimeRemaining = Mathf.Max(skyFlightTimeRemaining, duration);
        }

        public void Reset(float scrollX)
        {
            CanvasY = ground.GroundY(scrollX + CanvasX) - radius;
            VerticalVelocity = 0f;
            Speed = SpeedBase;
            OnGround = true;
            Airborne = false;
            Angle = 0f;
            IsDiving = false;
            holdWasDownhill = false;
            airborneTime = 0f;
            prevHolding = false;
        }

        public void Step(float dt, float scrollX, bool holding)
        {
            JustLandedGreatSlide = false;
            JustLandedMiss = false;
            JustLaunched = false;
            bool wasOnGround = OnGround;

            float worldBirdX = scrollX + CanvasX;
            float slope = ground.GroundSlope(worldBirdX);

            if (skyFlightTimeRemaining > 0f) skyFlightTimeRemaining -= dt;
            bool skyFlightActive = skyFlightTimeRemaining > 0f;

            // 공중 다이브: 비행 중 첫 클릭(press) 순간에 즉각 아래 방향 속도로 전환.
            // Sky Flight 버프 중에는 비활성 — 하늘 비행 연출을 방해하지 않기 위함.
            bool justPressed = holding && !prevHolding;
            if (justPressed && Airborne && !skyFlightActive)
            {
                // 아래로 강하게 꺾기 — 현재 위쪽 속도도 덮어씌워 즉각 반응
                VerticalVelocity = AirDiveVelocity;
                // 공중 다이브 후 착지도 의도된 행동으로 인정 — Great Slide 판정 허용
                holdWasDownhill = true;
            }
            prevHolding = holding;

            if (skyFlightActive)
            {
                // 요청("좀더 속도감있게"): 버프 도중엔 평소의 감속 로직을 끄고
                // 최고 속도로 고정 -- 병아리가 실제로 붕 뜨는 것만으론 느리게
                // 흘러가는 느낌이라, 지형/코인/구름이 아래로 빠르게 스쳐 지나가는
                // 체감 속도가 있어야 "빠르게 하늘을 가른다"는 느낌이 남.
                Speed = SpeedMax;
            }
            else
            {
                if (Speed > SpeedBase) Speed -= 90f * dt;
                if (Speed < SpeedBase) Speed += 60f * dt;
                Speed = Mathf.Clamp(Speed, SpeedMin, SpeedMax);
            }

            // Sky Flight 버프 활성 중엔 `holding` 여부와 무관하게 중력 오버라이드 —
            // 구름 위를 우아하게, 대부분 손을 떼고 활강하는 연출이지 플레이어가 조작하는 다이브가 아님.
            float g = skyFlightActive ? SkyFlightGravity : (holding ? GravHold : GravAir);
            VerticalVelocity += g * dt;
            CanvasY += VerticalVelocity * dt;

            float groundY = ground.GroundY(worldBirdX) - radius;
            IsDiving = false;

            if (CanvasY >= groundY)
            {
                if (Airborne)
                {
                    Airborne = false;
                    if (airborneTime >= MinAirborneTimeForJudging)
                    {
                        if (holdWasDownhill) JustLandedGreatSlide = true;
                        else JustLandedMiss = true;
                        holdWasDownhill = false;

                        // 오르막 착지: 타이밍을 놓치고 올라가는 경사에 떨어진 경우 즉시 최저 속도.
                        // 연속 바운스로 에너지를 조금씩 잃는 기존 UphillDecelRate와 별개로
                        // "이 착지는 명백히 실패"임을 플레이어가 체감할 수 있도록 명확히 감속.
                        if (!skyFlightActive && slope < -LandingUphillThreshold)
                            Speed = SpeedMin;
                    }
                    airborneTime = 0f;
                }

                CanvasY = groundY;
                OnGround = true;
                VerticalVelocity = slope * Speed;

                if (holding && slope > DownhillSlopeThreshold)
                {
                    holdWasDownhill = true;
                    IsDiving = true;
                    Speed = Mathf.Min(SpeedMax, Speed + DiveAccel * dt);
                }

                // 급경사 오르막 페널티: 경사가 UphillSlopeThreshold 초과분만큼 추가 감속.
                // 낮은 속도로 뾰족한 언덕에 접근하면 바운스마다 속도를 잃어 힘겹게 느껴짐 —
                // 유저가 가파른 언덕을 미리 인지하고 속도를 확보하거나 우회를 선택하도록 유도.
                if (!skyFlightActive && slope < -UphillSlopeThreshold)
                {
                    float uphillPenalty = (-slope - UphillSlopeThreshold) * UphillDecelRate;
                    Speed -= uphillPenalty * dt;
                    Speed = Mathf.Clamp(Speed, SpeedMin, SpeedMax);
                }

                if (slope < LaunchSlopeThreshold && Speed > SpeedBase * LaunchSpeedFactor)
                {
                    VerticalVelocity = slope * Speed * LaunchVelocityFactor;
                    OnGround = false;
                    Airborne = true;
                }
            }
            else
            {
                OnGround = false;
                if (!Airborne && VerticalVelocity < 0f) Airborne = true;
            }

            if (Airborne) airborneTime += dt;
            if (wasOnGround && Airborne) JustLaunched = true;

            float targetAngle = Mathf.Atan2(VerticalVelocity, Speed);
            Angle += (targetAngle - Angle) * Mathf.Min(1f, dt * 10f);
        }
    }
}
