using UnityEngine;

namespace HillyWings
{
    // 참조: 다이빙 중 spawnDust()(60fps 프레임당 ~50% 확률),
    // Fever 활성 중 spawnStar()(60fps 프레임당 ~60% 확률). 두 개의 작은
    // 상시 활성 ParticleSystem — 공유 단발 FX/PickupBurst가 아님.
    // 새의 자식으로 붙어 발사 포인트를 추적하지만, simulationSpace=World라서
    // 이미 나온 입자는 새를 따라가지 않고 트레일로 뒤에 남음.
    public class BirdTrailParticles : MonoBehaviour
    {
        [SerializeField] private float dustChancePer60fpsFrame = 0.5f;
        [SerializeField] private float starChancePer60fpsFrame = 0.6f;

        private BirdController bird;
        private FeverSystem fever;
        private ParticleSystem dustPs;
        private ParticleSystem starPs;

        public void Configure(BirdController birdRef, FeverSystem feverRef)
        {
            bird = birdRef;
            fever = feverRef;
        }

        private void Awake()
        {
            var dustTex = ProceduralSprite.CreateCircle(10, new Color(0.88f, 0.84f, 0.76f, 0.85f)).texture;
            dustPs = CreateSystem("DustTrail", dustTex, lifetime: 0.4f, speed: 1.5f, size: 0.4f, gravity: 0.3f, sortOrder: 8);

            var starTex = ProceduralSprite.CreateCircle(10, new Color(1f, 0.85f, 0.3f)).texture;
            starPs = CreateSystem("StarTrail", starTex, lifetime: 0.7f, speed: 1f, size: 0.35f, gravity: 0.1f, sortOrder: 11);
        }

        private ParticleSystem CreateSystem(string name, Texture2D tex, float lifetime, float speed, float size, float gravity, int sortOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();

            var main = ps.main;
            main.loop = false;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;

            var emission = ps.emission;
            emission.enabled = false; // 수동 Emit만 허용, Update()에서 구동

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.15f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            renderer.material = mat;
            renderer.sortingOrder = sortOrder;

            return ps;
        }

        private void Update()
        {
            if (bird == null) return;

            // 참조 확률은 60fps 가정 프레임당 값 —
            // dt로 스케일해서 프레임레이트가 달라도 기대 발생 빈도가 유지됨.
            float frameScale = Time.deltaTime * 60f;

            if (bird.IsDiving && Random.value < dustChancePer60fpsFrame * frameScale)
                dustPs.Emit(1);

            if (fever != null && fever.IsActive && Random.value < starChancePer60fpsFrame * frameScale)
                starPs.Emit(1);
        }
    }
}
