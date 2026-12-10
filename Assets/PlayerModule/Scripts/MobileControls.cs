using UnityEngine;
using UnityEngine.UI;

public sealed class MobileControls : MonoBehaviour
{
    [SerializeField] private PlayerController playerController;
    [SerializeField] private PlayerGrab playerGrab;
    [SerializeField] private Image rotateLeftImage;
    [SerializeField] private Image rotateRightImage;
    [SerializeField] private Color idleButtonColor = new Color(0.13f, 0.12f, 0.18f, 0.96f);
    [SerializeField] private Color activeButtonColor = new Color(0.78f, 0.58f, 0.2f, 1f);

    private bool rotateLeftHeld;
    private bool rotateRightHeld;

    public void Bind(PlayerController controller, PlayerGrab grab)
    {
        playerController = controller;
        playerGrab = grab;
    }

    public void SetJoystick(Vector2 direction, bool active)
    {
        if (playerController != null)
            playerController.SetMobileMovement(direction, active);
    }

    public void ToggleGrabDrop()
    {
        if (playerGrab != null)
            playerGrab.ToggleGrab();
    }

    public void SetRotationHeld(bool clockwise, bool held)
    {
        if (clockwise)
            rotateRightHeld = held;
        else
            rotateLeftHeld = held;

        if (rotateLeftImage != null)
            rotateLeftImage.color = rotateLeftHeld ? activeButtonColor : idleButtonColor;
        if (rotateRightImage != null)
            rotateRightImage.color = rotateRightHeld ? activeButtonColor : idleButtonColor;

        if (playerGrab != null)
            playerGrab.SetRotationInput((rotateRightHeld ? 1f : 0f) - (rotateLeftHeld ? 1f : 0f));
    }

    private void OnDisable()
    {
        rotateLeftHeld = false;
        rotateRightHeld = false;

        if (playerController != null)
            playerController.SetMobileMovement(Vector2.zero, false);
        if (playerGrab != null)
            playerGrab.SetRotationInput(0f);
    }
}
