using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VN.Save
{
    // ───────────────────────── 데이터 클래스 ─────────────────────────
    // JsonUtility는 Dictionary를 지원하지 않으므로 List<Pair>로 저장합니다.

    [Serializable] public class IntVar  { public string key; public int value; }
    [Serializable] public class BoolVar { public string key; public bool value; }

    [Serializable]
    public class CharacterState
    {
        public string id;          // 캐릭터 ID
        public string expression;  // 표정
        public string position;    // left / center / right 등
    }

    /// <summary>슬롯별 진행 상태</summary>
    [Serializable]
    public class SaveData
    {
        public int version = SaveManager.CurrentVersion;
        public string savedAt;            // ISO 8601
        public float playTimeSeconds;
        public string chapterTitle;       // 슬롯 UI에 보여줄 요약 텍스트

        // 스크립트 위치
        public string scriptId;           // 현재 스크립트(씬/챕터) ID
        public int lineIndex;             // 현재 줄(노드) 인덱스

        // 변수
        public List<IntVar> intVars = new List<IntVar>();
        public List<BoolVar> flags = new List<BoolVar>();

        // 화면 상태
        public string background;
        public string bgm;
        public List<CharacterState> characters = new List<CharacterState>();

        // 백로그 (최근 N개만)
        public List<string> backlog = new List<string>();
    }

    /// <summary>슬롯과 무관한 전역 데이터 (읽은 대사, 엔딩, 설정)</summary>
    [Serializable]
    public class GlobalData
    {
        public int version = SaveManager.CurrentVersion;
        public List<string> readLines = new List<string>();   // "scriptId:lineIndex"
        public List<string> unlockedEndings = new List<string>();
        public float textSpeed = 0.5f;
        public float bgmVolume = 0.8f;
        public float sfxVolume = 0.8f;
        public float voiceVolume = 1f;

        [NonSerialized] HashSet<string> _readSet;

        public bool IsRead(string scriptId, int line)
        {
            EnsureSet();
            return _readSet.Contains(scriptId + ":" + line);
        }

        public void MarkRead(string scriptId, int line)
        {
            EnsureSet();
            if (_readSet.Add(scriptId + ":" + line))
                readLines.Add(scriptId + ":" + line);
        }

        void EnsureSet()
        {
            if (_readSet == null) _readSet = new HashSet<string>(readLines);
        }
    }

    // ───────────────────────── 저장 매니저 ─────────────────────────

    public static class SaveManager
    {
        public const int CurrentVersion = 1;
        public const int SlotCount = 20;
        public const int AutoSaveSlot = 0;   // 0번은 자동 저장용으로 예약
        public const string PlayerNamePreferenceKey = "VisualNovelPlayerName_v2";

        static string Dir => Application.persistentDataPath;
        static string SlotPath(int slot)  => Path.Combine(Dir, $"save_{slot:00}.json");
        static string ThumbPath(int slot) => Path.Combine(Dir, $"save_{slot:00}.png");
        static string GlobalPath          => Path.Combine(Dir, "global.json");

        // ── 슬롯 저장 / 불러오기 ──

        public static bool Save(int slot, SaveData data, Texture2D thumbnail = null)
        {
            try
            {
                data.version = CurrentVersion;
                data.savedAt = DateTime.Now.ToString("o");
                WriteAtomic(SlotPath(slot), JsonUtility.ToJson(data, false));

                if (thumbnail != null)
                    File.WriteAllBytes(ThumbPath(slot), thumbnail.EncodeToPNG());

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] 슬롯 {slot} 저장 실패: {e}");
                return false;
            }
        }

        public static SaveData Load(int slot)
        {
            string path = SlotPath(slot);
            if (!File.Exists(path)) return null;

            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                return Migrate(data);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] 슬롯 {slot} 불러오기 실패: {e}");
                return null;   // 손상된 파일: 게임이 죽지 않고 null 반환
            }
        }

        public static bool Exists(int slot) => File.Exists(SlotPath(slot));

        public static void Delete(int slot)
        {
            if (File.Exists(SlotPath(slot)))  File.Delete(SlotPath(slot));
            if (File.Exists(ThumbPath(slot))) File.Delete(ThumbPath(slot));
        }

        public static void ResetPlayerName(params string[] legacyScriptIds)
        {
            PlayerPrefs.DeleteKey(PlayerNamePreferenceKey);

            if (legacyScriptIds != null)
            {
                foreach (string scriptId in legacyScriptIds)
                {
                    if (!string.IsNullOrEmpty(scriptId))
                    {
                        PlayerPrefs.DeleteKey($"PlayerName_{scriptId}_v2");
                    }
                }
            }

            PlayerPrefs.Save();
        }

        /// <summary>슬롯 UI용 썸네일 로드 (없으면 null). 사용 후 Destroy 해주세요.</summary>
        public static Texture2D LoadThumbnail(int slot)
        {
            string path = ThumbPath(slot);
            if (!File.Exists(path)) return null;

            var tex = new Texture2D(2, 2);
            return tex.LoadImage(File.ReadAllBytes(path)) ? tex : null;
        }

        // ── 전역 데이터 ──

        public static GlobalData LoadGlobal()
        {
            if (!File.Exists(GlobalPath)) return new GlobalData();
            try { return JsonUtility.FromJson<GlobalData>(File.ReadAllText(GlobalPath)) ?? new GlobalData(); }
            catch (Exception e)
            {
                Debug.LogError($"[Save] 전역 데이터 로드 실패: {e}");
                return new GlobalData();
            }
        }

        public static void SaveGlobal(GlobalData data)
        {
            try { WriteAtomic(GlobalPath, JsonUtility.ToJson(data, false)); }
            catch (Exception e) { Debug.LogError($"[Save] 전역 데이터 저장 실패: {e}"); }
        }

        // ── 내부 유틸 ──

        /// <summary>임시 파일에 쓴 뒤 교체 → 저장 도중 꺼져도 기존 파일이 보존됨</summary>
        static void WriteAtomic(string path, string contents)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, contents);

            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>구버전 세이브를 최신 구조로 변환</summary>
        static SaveData Migrate(SaveData data)
        {
            if (data == null) return null;

            // 예) 버전 2에서 필드가 바뀌었다면:
            // if (data.version < 2) { /* 변환 로직 */ data.version = 2; }

            data.version = CurrentVersion;
            return data;
        }

        // ── 썸네일 캡처 ──

        /// <summary>프레임 끝에서 화면을 캡처해 축소한 뒤 콜백으로 전달</summary>
        public static IEnumerator CaptureThumbnail(int width, int height, Action<Texture2D> onDone)
        {
            yield return new WaitForEndOfFrame();

            Texture2D full = ScreenCapture.CaptureScreenshotAsTexture();
            var rt = RenderTexture.GetTemporary(width, height);
            Graphics.Blit(full, rt);

            var prev = RenderTexture.active;
            RenderTexture.active = rt;

            var thumb = new Texture2D(width, height, TextureFormat.RGB24, false);
            thumb.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            thumb.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(full);

            onDone?.Invoke(thumb);
        }
    }

    // ───────────────────────── 사용 예시 ─────────────────────────
    // 게임 로직 쪽(VNManager 등)에서 이런 식으로 연결하세요.

    /*
    public class VNManager : MonoBehaviour
    {
        public GlobalData Global;
        float playTime;

        void Awake()  => Global = SaveManager.LoadGlobal();
        void Update() => playTime += Time.unscaledDeltaTime;

        // 현재 게임 상태 → SaveData
        SaveData BuildSnapshot()
        {
            var d = new SaveData
            {
                playTimeSeconds = playTime,
                scriptId        = currentScriptId,
                lineIndex       = currentLine,
                background      = bgImageName,
                bgm             = bgmName,
                chapterTitle    = currentChapterTitle,
            };
            foreach (var kv in intVars) d.intVars.Add(new IntVar  { key = kv.Key, value = kv.Value });
            foreach (var kv in flags)   d.flags.Add (new BoolVar { key = kv.Key, value = kv.Value });
            foreach (var c in activeCharacters)
                d.characters.Add(new CharacterState { id = c.id, expression = c.expression, position = c.position });
            d.backlog = backlog.GetRange(Mathf.Max(0, backlog.Count - 50), Mathf.Min(50, backlog.Count));
            return d;
        }

        // 저장: 입력 대기 상태일 때만 호출할 것
        public void SaveToSlot(int slot)
        {
            StartCoroutine(SaveRoutine(slot));
        }

        IEnumerator SaveRoutine(int slot)
        {
            Texture2D thumb = null;
            yield return SaveManager.CaptureThumbnail(320, 180, t => thumb = t);
            SaveManager.Save(slot, BuildSnapshot(), thumb);
            Destroy(thumb);
        }

        // 불러오기: 상태 복원 후 화면을 다시 구성
        public void LoadFromSlot(int slot)
        {
            var d = SaveManager.Load(slot);
            if (d == null) return;

            playTime = d.playTimeSeconds;
            intVars  = d.intVars.ToDictionary(v => v.key, v => v.value);
            flags    = d.flags.ToDictionary(v => v.key, v => v.value);
            backlog  = d.backlog;

            LoadScript(d.scriptId);
            RestoreScreen(d.background, d.bgm, d.characters);  // 배경/BGM/캐릭터 재배치
            GoToLine(d.lineIndex);
        }

        // 종료 시 전역 데이터 저장
        void OnApplicationQuit() => SaveManager.SaveGlobal(Global);
    }
    */
}
