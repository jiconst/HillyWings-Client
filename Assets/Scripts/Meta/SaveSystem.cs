using System.IO;
using UnityEngine;

namespace HillyWings
{
    // 최고 점수: PlayerPrefs(M4, 스펙: "PlayerPrefs는 최고점수만").
    // 나머지(코인, Nest Multiplier 보너스, 데일리 미션 날짜/진행):
    // JsonUtility + Application.persistentDataPath(M5).
    // 프로젝트 규칙에 따라 싱글톤(GameManager/ScoreManager/SaveSystem만 허용).
    // CoinWallet/DailyMissions/NestMultiplier가 Data를 통해 읽고 쓰고 Save() 호출 —
    // SaveSystem 자체는 게임 로직 의견이 없고, 그냥 직렬화 + 파일 I/O 경계임.
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }

        private const string BestScoreKey = "HillyWings.BestScore";
        private const string SaveFileName = "hillywings_save.json";

        public int BestScore { get; private set; }
        public SaveData Data { get; private set; }

        private string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        private void Awake()
        {
            Instance = this;
            BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
            Data = LoadData();
        }

        // 이 점수가 새 최고 기록이면 true 반환.
        public bool SubmitScore(int score)
        {
            if (score <= BestScore) return false;
            BestScore = score;
            PlayerPrefs.SetInt(BestScoreKey, BestScore);
            PlayerPrefs.Save();
            return true;
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(Data, prettyPrint: true));
            }
            catch (IOException e)
            {
                Debug.LogWarning($"HillyWings: save failed ({e.Message})");
            }
        }

        private SaveData LoadData()
        {
            try
            {
                if (File.Exists(SavePath))
                    return JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            }
            catch (IOException e)
            {
                Debug.LogWarning($"HillyWings: load failed, starting fresh ({e.Message})");
            }
            return new SaveData();
        }
    }
}
