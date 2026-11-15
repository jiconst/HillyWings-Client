using UnityEngine;

namespace HillyWings
{
    // 모든 픽업 버스트(코인/스피드/구름)에 공유되는 단일 재사용 가능 ParticleSystem.
    // 발생은 수동(Burst()) 방식으로 루프가 아님 — 픽업마다 Instantiate/Destroy 없음,
    // 파티클 시스템 자체가 Unity의 풀링 발생 버퍼를 사용.
    public class PickupBurst : MonoBehaviour
    {
        [SerializeField] private float startLifetime = 0.5f;
        [SerializeField] private float startSpeed = 3f;
        [SerializeField] private float startSize = 0.5f;

        private ParticleSystem ps;

        private void Awake()
        {
            ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop();

            var main = ps.main;
            main.loop = false;
            main.startLifetime = startLifetime;
            main.startSpeed = startSpeed;
            main.startSize = startSize;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.6f;

            var emission = ps.emission;
            emission.enabled = false; // Burst()가 수동으로 Emit() 호출

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Sprites/Default");
            renderer.material = new Material(shader);
        }

        public void Burst(Vector3 worldPos, Color color, int count)
        {
            transform.position = worldPos;
            var main = ps.main;
            main.startColor = color;
            ps.Emit(count);
        }
    }
}
