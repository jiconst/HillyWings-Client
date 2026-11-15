using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace HillyWings
{
    // HillyWings-Server 백엔드(~/src/HillyWings-Server, 별도 Python/FastAPI
    // 코드베이스 — 전체 API는 해당 README 참고)를 위한 얇은 UnityWebRequest 래퍼.
    // async/await 대신 Action<T> 콜백 기반 코루틴 — 이 코드베이스의 기존
    // 이벤트/콜백 스타일과 일치, C# async를 새로 도입하지 않음.
    //
    // 모든 호출은 예외 대신 ApiResult.Success == false로 실패를 보고함.
    // 이 프로젝트에서 특히 중요: 로그인은 선택 사항(CLAUDE.md/AuthService 참고),
    // 서버에 연결할 수 없어도 게임은 완전 오프라인으로 동작해야 함 —
    // 호출자는 요청 성공을 가정하면 안 됨.
    public class ApiClient : MonoBehaviour
    {
        [SerializeField] private string baseUrl = "http://localhost:8000";
        [SerializeField] private float timeoutSeconds = 10f;

        // 이 프로젝트 전체가 런타임에 프리팹 없이 조립됨(GameBootstrapper 참고).
        // 런타임 추가 컴포넌트의 [SerializeField] 기본값은 이 호출 없이는
        // 그게 전부 — GameBootstrapper가 자체 apiBaseUrl 필드(인스펙터 편집 가능,
        // 씬에 직접 배치된 유일한 것)를 노출하고 여기에 전달.
        public void Configure(string serverBaseUrl)
        {
            if (!string.IsNullOrEmpty(serverBaseUrl)) baseUrl = serverBaseUrl;
        }

        // 로그인 후 AuthService가 설정; 이후 모든 요청에 Bearer 헤더로 전송.
        // 익명 호출(회원가입, 로그인, 공개 랭킹)에는 null/빈 값으로 둠.
        public string AuthToken { get; set; }

        public struct ApiResult<T>
        {
            public bool Success;
            public T Data;
            public long StatusCode;
            public string Error; // server's {"detail": "..."} message when available, else a network-level error
        }

        // FastAPI 에러 바디 형태는 에러 발생 위치에 따라 다름:
        // 직접 `raise HTTPException(status_code=..., detail="...")`(401/409)은
        // 평문 문자열, Pydantic 자동 요청 검증(422 — 예: 비밀번호 너무 짧음)은
        // {"msg": "...", ...} 객체 LIST. JsonUtility는 하나의 필드를
        // "문자열이기도 하고 배열이기도 한" 형태로 역직렬화 못하므로
        // DTO를 둘로 분리 — TryExtractServerErrorDetail이 상태 코드 기반으로 선택.
        [Serializable]
        private class ErrorDetail
        {
            public string detail;
        }

        [Serializable]
        private class ValidationErrorItem
        {
            public string msg;
        }

        [Serializable]
        private class ValidationErrorDetail
        {
            public ValidationErrorItem[] detail;
        }

        public void Get<T>(string path, Action<ApiResult<T>> callback)
        {
            StartCoroutine(SendRequest(UnityWebRequest.Get(baseUrl + path), callback));
        }

        public void Post<T>(string path, Action<ApiResult<T>> callback) => Post(path, null, callback);

        public void Post<T>(string path, object body, Action<ApiResult<T>> callback)
        {
            StartCoroutine(SendRequest(BuildJsonRequest(path, "POST", body), callback));
        }

        public void Put<T>(string path, object body, Action<ApiResult<T>> callback)
        {
            StartCoroutine(SendRequest(BuildJsonRequest(path, "PUT", body), callback));
        }

        private UnityWebRequest BuildJsonRequest(string path, string method, object body)
        {
            string json = body != null ? JsonUtility.ToJson(body) : "{}";
            var request = new UnityWebRequest(baseUrl + path, method);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            return request;
        }

        private IEnumerator SendRequest<T>(UnityWebRequest request, Action<ApiResult<T>> callback)
        {
            request.timeout = Mathf.CeilToInt(timeoutSeconds);
            if (!string.IsNullOrEmpty(AuthToken))
                request.SetRequestHeader("Authorization", "Bearer " + AuthToken);

            yield return request.SendWebRequest();

            var result = new ApiResult<T> { StatusCode = request.responseCode };

            if (request.result != UnityWebRequest.Result.Success)
            {
                result.Success = false;
                result.Error = TryExtractServerErrorDetail(request) ?? request.error;
                callback?.Invoke(result);
                request.Dispose();
                yield break;
            }

            try
            {
                result.Data = JsonUtility.FromJson<T>(request.downloadHandler.text);
                result.Success = true;
            }
            catch (Exception e)
            {
                result.Success = false;
                result.Error = "서버 응답 파싱 실패: " + e.Message;
            }

            callback?.Invoke(result);
            request.Dispose();
        }

        // FastAPI 에러 응답은 {"detail": "..."} 형태 — 존재할 경우(예: "login_id
        // already taken") UnityWebRequest의 일반 "HTTP/1.1 409 Conflict" 대신
        // 이 사람이 읽을 수 있는 메시지를 노출. 422는 검증 에러 배열 형태로
        // 특수 처리(ValidationErrorDetail 주석 참고) — 이 없으면 "비밀번호 너무
        // 짧음" 회원가입 시도가 플레이어에게 실제 원인 대신 무의미한 일반 에러로
        // 떨어짐("서버 고장"으로 읽힘, 실제 원인: JsonUtility가 배열을 string
        // 필드로 못 읽어서 조용히 실패 → request.error로 폴백).
        private static string TryExtractServerErrorDetail(UnityWebRequest request)
        {
            string body = request.downloadHandler?.text;
            if (string.IsNullOrEmpty(body)) return null;

            if (request.responseCode == 422)
            {
                try
                {
                    var parsed = JsonUtility.FromJson<ValidationErrorDetail>(body);
                    if (parsed?.detail == null || parsed.detail.Length == 0) return null;
                    var messages = new string[parsed.detail.Length];
                    for (int i = 0; i < parsed.detail.Length; i++) messages[i] = parsed.detail[i].msg;
                    return string.Join(" / ", messages);
                }
                catch
                {
                    return null;
                }
            }

            try
            {
                var parsed = JsonUtility.FromJson<ErrorDetail>(body);
                return parsed?.detail;
            }
            catch
            {
                return null;
            }
        }
    }
}
