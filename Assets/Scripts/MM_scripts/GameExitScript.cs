using UnityEngine;

public class GameExitScript : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void OnExitButtonClick()
    {
    #if UNITY_EDITOR
    // 에디터에서는 Application.Quit()이 동작하지 않으므로 플레이 모드를 종료
    UnityEditor.EditorApplication.isPlaying = false;
    #else
    Application.Quit();
    #endif
}
}
