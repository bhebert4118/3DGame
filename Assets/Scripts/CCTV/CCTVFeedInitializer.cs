using UnityEngine;

[DefaultExecutionOrder(-1000)]
public sealed class CCTVFeedInitializer : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField] private RenderTexture targetFeed;
    [SerializeField] private Camera decoyCamera;
    [SerializeField] private RenderTexture decoyFeed;

    private void Awake()
    {
        InitializeFeedCamera(targetCamera, targetFeed);
        InitializeFeedCamera(decoyCamera, decoyFeed);
    }

    private static void InitializeFeedCamera(Camera feedCamera, RenderTexture feed)
    {
        if (feedCamera == null)
            return;

        // Keep a feed camera from ever falling through to the gameplay display.
        feedCamera.enabled = false;

        if (feed == null)
        {
            Debug.LogError($"CCTV feed camera '{feedCamera.name}' has no RenderTexture assigned.", feedCamera);
            return;
        }

        feedCamera.targetTexture = feed;
        feedCamera.targetDisplay = 1; // Display 2 is only a fallback; the RenderTexture is the real output.
        feedCamera.depth = -2f;

        if (!feed.IsCreated() && !feed.Create())
        {
            Debug.LogError($"CCTV RenderTexture '{feed.name}' could not be created.", feedCamera);
            return;
        }

        feedCamera.enabled = true;
    }
}
