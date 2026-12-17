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
        // 지형 크기 상향(언덕 진폭 0.18~0.26×H)에 맞춰 중력 상향 조정.
        // 900 → 1400: 더 묵직한 낙하감, 다이브 타이밍 긴장감 강화.
        public const float GravAir = 1400f;
        // Hold 중력 비례 상향 (2600 → 3600). GravAir 대비 약 2.6×로 강한 다이브 반응 유지.
        public const float GravHold = 3600f;
        public const float SpeedBase = 360f;
        // SpeedMax 상향(980→1150): 연속 다이브로 탄성이 쌓여 더 높은 속도까지 도달 가능.
        public const float SpeedMax = 1150f;
        // SpeedMin(300→330): LaunchSpeedFactor 임계값(SpeedBase×0.90=324)보다 높게 유지.
        // 섬 전환 착지처럼 가파른 경사(SpeedMin 페널티 발생)에서도 즉시 재발사 가능.
        public const float SpeedMin = 330f;
        // 다이브 가속 상향(600→750): 한 번의 다이브로 얻는 탄력 증가.
        public const float DiveAccel = 750f;

        // 섬 전환 비행용 약한 중력 — GravAir의 ~15%로 몇 초 동안 떠 있을 만큼 가벼움.
        public const float SkyFlightGravity = 220f;

        // Sky Flight 중 최고 높이 제한 — canvas Y (상단=0, 아래로 증가)
        // 화면 상단에서 60px 여유를 두고 더 위로 못 올라가게 막음
        public const float SkyFlightMinY = 60f;

        // 지형 크기·중력 상향에 맞춰 발사 조건 강화 — 발사가 희귀해져 타이밍 보람 증가.
        // DownhillSlopeThreshold 0.04→0.10: 명확히 내리막인 경우에만 Great Slide 인정.
        // LaunchSlopeThreshold -0.07→-0.18: 적당히 가파른 오르막에서만 발사.
        // LaunchSpeedFactor 0.75→0.90: SpeedBase의 90% 이상 속도 필요.
        public const float DownhillSlopeThreshold = 0.10f;
        public const float LaunchSlopeThreshold = -0.18f;
        public const float LaunchSpeedFactor = 0.90f;
        // 발사 수직속도 배율(2.0→1.6): LaunchMaxAngleFactor 각도 캡과 함께 작동.
        // 가파른 경사에서 각도가 수직이 아닌 포물선이 되도록 균형 조정.
        public const float LaunchVelocityFactor = 1.6f;
        // 발사 최대 각도 제한: 수직속도 ≤ 수평속도 × 이 값. 1.0 = 최대 45°.
        // 급경사 오르막에서도 "앞으로 날아가는" 포물선 궤도 보장.
        public const float LaunchMaxAngleFactor = 1.0f;

        // 급경사 오르막 페널티 — 경사가 이 값보다 가파른 오르막에서 추가 감속.
        // UphillDecelRate 대폭 완화(200→90): 다이브로 얻은 탄성이 언덕 꼭대기까지 전달되도록.
        // "언덕 위에서 힘이 줄어드는" 현상 개선 — 운동량이 정점까지 살아있음.
        public const float UphillSlopeThreshold = 0.22f;
        public const float UphillDecelRate = 90f;

        // 공중 다이브: 비행 중 첫 클릭 시 아래 방향으로 더해지는 충격값.
        // 덮어씌우기가 아닌 더하기 → 상승 중 클릭하면 짧은 포물선 후 하강,
        // 이미 하강 중이면 가속. 그 후 GravHold(2600)가 계속 아래로 당김.
        public const float AirDiveImpulse = 350f;
        // SpeedBase 초과 시 감속 / 미달 시 가속 — Step()에서 매 프레임 적용.
        // SpeedDecayRate 추가 완화(60→30): 다이브 탄성을 더 오래 보존, 연속 언덕에서 탄성 누적.
        // SpeedRecoverRate 유지: 느려진 후 빠른 복구로 "앞으로 달리고 싶은 새" 느낌.
        public const float SpeedDecayRate = 30f;
        public const float SpeedRecoverRate = 120f;
        // 완화된 발사 임계값으로 인해 거의 평평한 언덕 꼭대기에서 짧은 의도치 않은
        // 미세 뜀(곡률만으로 몇 프레임 Airborne)이 발생 가능. 모든 블립을 실패로
        // 판정하면 스트릭이 계속 리셋됨. 이보다 짧은 비행은 판정 완전히 무시 —
        // holdWasDownhill은 그대로 유지되어 진짜 진행 중인 다이브가 지형 흔들림으로
        // 패널티를 받지 않음.
        public const float MinAirborneTimeForJudging = 0.15f;

        // 오르막 착지 패널티 임계값: 이 값보다 가파른 오르막 착지만 SpeedMin 패널티 적용.
        // 0.03 → 0.12: 거의 평지도 패널티를 주던 걸 완화해 갑작스러운 감속 충격 제거.
        public const float LandingUphillThreshold = 0.12f;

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
                // 덮어씌우기 대신 아래 방향 충격을 더함:
                //   위로 vy=-300 → vy=-300+350=+50 → 잠깐 더 오르다 포물선 그리며 하강
                //   위로 vy=-100 → vy=+250 → 즉시 하강 시작
                // 이후 GravHold(2600)가 계속 작용해 자연스럽게 가속 하강
                VerticalVelocity += AirDiveImpulse;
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
                if (Speed > SpeedBase) Speed -= SpeedDecayRate * dt;
                if (Speed < SpeedBase) Speed += SpeedRecoverRate * dt;
                Speed = Mathf.Clamp(Speed, SpeedMin, SpeedMax);
            }

            // Sky Flight 버프 활성 중엔 `holding` 여부와 무관하게 중력 오버라이드 —
            // 구름 위를 우아하게, 대부분 손을 떼고 활강하는 연출이지 플레이어가 조작하는 다이브가 아님.
            float g = skyFlightActive ? SkyFlightGravity : (holding ? GravHold : GravAir);
            VerticalVelocity += g * dt;
            CanvasY += VerticalVelocity * dt;

            // Sky Flight 중 화면 상단 이탈 방지 — 위로 튀어나가면 속도를 0으로 꺾음
            if (skyFlightActive && CanvasY < SkyFlightMinY)
            {
                CanvasY = SkyFlightMinY;
                if (VerticalVelocity < 0f) VerticalVelocity = 0f;
            }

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

                // SkyFlight 중 재발사 방지 — 섬 전환 비행/오브 비행 중 추가 발사로
                // 궤도가 급격히 꺾이는 현상을 막음.
                if (!skyFlightActive && slope < LaunchSlopeThreshold && Speed > SpeedBase * LaunchSpeedFactor)
                {
                    // 각도 캡: 수직속도를 수평속도의 LaunchMaxAngleFactor배로 제한(최대 45°).
                    // 급경사(slope≈-1)에서도 수직이 아닌 앞으로 날아가는 포물선 보장.
                    float rawVY = slope * Speed * LaunchVelocityFactor;
                    VerticalVelocity = Mathf.Max(rawVY, -Speed * LaunchMaxAngleFactor);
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
            // 8f → 10f 대비 살짝 완만한 회전으로 급격한 방향 전환 시 덜 뚝뚝 끊기는 느낌
            Angle += (targetAngle - Angle) * Mathf.Min(1f, dt * 8f);
        }
    }
}
