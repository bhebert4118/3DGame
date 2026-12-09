using UnityEngine;
using UnityEngine.InputSystem;

public class HUDTester : MonoBehaviour
{
    [SerializeField] private HUDController hudController;

    private void Update()
    {
        // Make sure a keyboard is connected before checking keys.
        if (Keyboard.current == null)
        {
            return;
        }

        // Test the different objectives.
        if (Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            hudController.SetObjective("Find a way into the jail");
        }

        if (Keyboard.current.digit2Key.wasPressedThisFrame)
        {
            hudController.SetObjective("Create a distraction");
        }

        if (Keyboard.current.digit3Key.wasPressedThisFrame)
        {
            hudController.SetObjective("Disable the CCTV");
        }

        if (Keyboard.current.digit4Key.wasPressedThisFrame)
        {
            hudController.SetObjective("Unlock the prison cell");
        }

        if (Keyboard.current.digit5Key.wasPressedThisFrame)
        {
            hudController.SetObjective("Rescue your friend");
        }

        // Test the interaction prompt.
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            hudController.ShowInteractionPrompt();
        }

        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            hudController.HideInteractionPrompt();
        }

        // Test the temporary notification.
        if (Keyboard.current.nKey.wasPressedThisFrame)
        {
            hudController.ShowNotification("CCTV DISABLED");
        }
    }
}