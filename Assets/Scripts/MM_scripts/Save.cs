using System.Collections.Generic;

[System.Serializable]
public class GameData
{
    public string currentSceneId;
    public int lineIndex;
    public Dictionary<string, int> variables; // 호감도 등의 변수

    // 생성자 초기화
    public GameData()
    {
        currentSceneId = "Prologue";
        lineIndex = 0;
        variables = new Dictionary<string, int>();
    }
}