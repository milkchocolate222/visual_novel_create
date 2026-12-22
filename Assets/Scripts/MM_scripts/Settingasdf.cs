using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VN.Save;

public class Settingasdf : MonoBehaviour
{
    public Vector2 settingPanelSize = new Vector2(1000f, 900f);
    public Sprite settingPanelSprite;
    public Font settingUIFont;

    private void Start()
    {
        Button openButton = GetComponent<Button>();
        if (openButton == null)
        {
            Debug.LogError("[메인 메뉴 설정] 설정 버튼에 Button 컴포넌트가 필요합니다.", this);
            return;
        }

        SettingsPanelUI settingsPanelUI = GetComponent<SettingsPanelUI>();
        if (settingsPanelUI == null) settingsPanelUI = gameObject.AddComponent<SettingsPanelUI>();

        settingsPanelUI.Initialize(
            openButton,
            null,
            settingPanelSize,
            settingPanelSprite,
            null,
            settingUIFont,
            "진도 초기화",
            ResetProgress);
    }

    private void ResetProgress()
    {
        SaveManager.ResetPlayerName("practice");

        for (int slot = 0; slot < SaveManager.SlotCount; slot++)
        {
            SaveManager.Delete(slot);
        }

        GlobalData globalData = SaveManager.LoadGlobal();
        if (globalData.readLines == null) globalData.readLines = new List<string>();
        else globalData.readLines.Clear();

        if (globalData.unlockedEndings == null) globalData.unlockedEndings = new List<string>();
        else globalData.unlockedEndings.Clear();

        SaveManager.SaveGlobal(globalData);
    }
}
