using System.Collections;
using TMPro;
using UnityEngine;

public class HUDController : MonoBehaviour
{
    [Header("Objective")]
    [SerializeField] private TMP_Text objectiveText;

    [Header("Interaction Prompt")]
    [SerializeField] private GameObject interactionPrompt;
    [SerializeField] private TMP_Text interactionPromptText;

    [Header("Notifications")]
    [SerializeField] private GameObject notificationPanel;
    [SerializeField] private TMP_Text notificationText;

    private Coroutine notificationCoroutine;

    private void Awake()
    {
        // These should only appear when something in the game triggers them.
        interactionPrompt.SetActive(false);
        notificationPanel.SetActive(false);
    }

    // Changes the current objective shown in the top-left.
    public void SetObjective(string newObjective)
    {
        objectiveText.text = "OBJECTIVE: " + newObjective;
    }

    // Shows the interaction prompt and lets us change the message if needed.
    public void ShowInteractionPrompt(string message = "[E] INTERACT")
    {
        interactionPromptText.text = message;
        interactionPrompt.SetActive(true);
    }

    public void HideInteractionPrompt()
    {
        interactionPrompt.SetActive(false);
    }

    // Shows a temporary notification near the top of the screen.
    public void ShowNotification(string message, float duration = 2f)
    {
        if (notificationCoroutine != null)
        {
            StopCoroutine(notificationCoroutine);
        }

        notificationCoroutine = StartCoroutine(
            ShowNotificationRoutine(message, duration)
        );
    }

    private IEnumerator ShowNotificationRoutine(string message, float duration)
    {
        notificationText.text = message;
        notificationPanel.SetActive(true);

        yield return new WaitForSeconds(duration);

        notificationPanel.SetActive(false);
        notificationCoroutine = null;
    }
}