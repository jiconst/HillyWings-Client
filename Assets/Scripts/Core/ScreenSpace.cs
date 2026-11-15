using UnityEngine;

namespace HillyWings
{
    // GroundSampler/BirdPhysics는 검증된 hilly-wings.html 원본과 동일한
    // 좌표 규약(원점 좌상단, x 오른쪽, y 아래 — "canvas space")으로 작성됨.
    // 이 규약을 유지하면 이식된 수식이 원본과 바이트 단위로 비교 가능.
    // Unity 월드 공간은 중앙 원점·y-up이므로, 변환은 오직 여기
    // 프레젠테이션 경계(메시 정점, transform.position)에서만 이루어짐.
    public static class ScreenSpace
    {
        public static float ViewWidth(float viewHeight, float aspect) => viewHeight * aspect;

        public static float ToWorldX(float canvasX, float viewHeight, float aspect) =>
            canvasX - ViewWidth(viewHeight, aspect) * 0.5f;

        public static float ToWorldY(float canvasY, float viewHeight) =>
            viewHeight * 0.5f - canvasY;

        // 카메라 X 위치는 항상 고정(CameraZoom M7은 transform.position.x를 이동하지 않음).
        // 따라서 줌아웃 시 고정된 수평 중심을 기준으로 양쪽에 대칭으로 여분 공간이 드러남 —
        // 오른쪽에만 넓어지는 게 아님. 여기서 반환하는 값은 카메라의 현재 orthographicSize
        // 기준 실제 화면 좌/우 canvas-space 경계. ToWorldX/ViewWidth는 기준 줌
        // (orthographicSize == viewHeight/2)을 항상 가정하는 것과 대조적.
        // 지형/코인/구름 생성은 반드시 이 범위를 샘플링해야 함 — [0, ViewWidth]를 쓰면
        // 줌아웃 시 가장자리가 빈 공간으로 보임.
        // (수직으로는 카메라 Y가 더 이상 고정이 아님 — CameraZoom의 skyBias 참조.
        // 하지만 여기서 TopEdge/BottomEdge에 해당하는 것이 필요 없음 — ToWorldY 기반
        // 콘텐츠는 월드 공간에 한 번만 배치되고, 지형/코인/구름처럼 재샘플링 되지 않고
        // 카메라가 이동하면 그냥 보이거나 숨겨지는 구조이기 때문.)
        public static float LeftEdgeCanvasX(float viewHeight, float aspect, float orthographicSize)
        {
            float baseline = ViewWidth(viewHeight, aspect);
            float visible = orthographicSize * 2f * aspect;
            return (baseline - visible) * 0.5f;
        }

        public static float RightEdgeCanvasX(float viewHeight, float aspect, float orthographicSize)
        {
            float baseline = ViewWidth(viewHeight, aspect);
            float visible = orthographicSize * 2f * aspect;
            return (baseline + visible) * 0.5f;
        }
    }
}
