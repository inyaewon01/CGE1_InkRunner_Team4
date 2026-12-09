using UnityEngine;

public class GuideUIManager : MonoBehaviour
{
    // 조작 안내 씬 닫기
    public void CloseGuideScene()
    {
        if (SceneManager.Instance == null)
        {
            Debug.LogError(
                "[GuideSceneManager] SceneManager를 찾을 수 없습니다."
            );
            return;
        }

        SceneManager.Instance.UnloadGuide();
    }
}
