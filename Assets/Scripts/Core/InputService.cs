using UnityEngine;
using UnityEngine.InputSystem;

namespace HillyWings
{
    // New Input System 패키지를 사용하는 최소한의 터치/마우스/키보드 입력 추상화
    // (이 프로젝트의 Active Input Handling은 "Input System Package"로 설정되어
    // 레거시 UnityEngine.Input은 사용 불가). 스페이스바 포함(스펙): 데스크톱
    // 테스트는 마우스 클릭 또는 스페이스, 모바일은 터치.
    public static class InputService
    {
        public static bool IsPointerHeld()
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
                return true;
            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
                return true;
            return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
        }

        public static bool IsPointerDownThisFrame()
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return true;
            return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        }

        // IsPointerDownThisFrame의 스페이스바 분기만 분리한 키보드 전용 변형.
        // M7: 시작 화면의 "아무 데나 탭해서 시작"이 실제 UGUI 전화면 버튼이 되면서
        // 마우스/터치는 이미 일반 UI 클릭 경로를 타므로 — 여기서 IsPointerDownThisFrame도
        // 함께 폴링하면 같은 클릭으로 BeginRun()이 두 번 호출됨. 스페이스바는
        // UGUI 클릭 경로가 없어서 여전히 직접 폴링해야 함.
        public static bool IsSpaceDownThisFrame()
        {
            return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        }

        // Unity 화면 공간(원점 좌하단, y-up). StartScreen(M6)에서 "런 시작" 탭과
        // UI 버튼 탭을 구분하는 데 사용 — OnGUI의 Rect 공간은 y-down이므로
        // GUI Rect와 비교할 때 호출자가 (pos.x, Screen.height - pos.y)로 변환 필요.
        public static Vector2 PointerPosition()
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
                return Touchscreen.current.primaryTouch.position.ReadValue();
            if (Mouse.current != null)
                return Mouse.current.position.ReadValue();
            return Vector2.zero;
        }
    }
}
