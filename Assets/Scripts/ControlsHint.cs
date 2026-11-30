using UnityEngine;
using UnityEngine.InputSystem;

public class ControlsHint : MonoBehaviour
{
    [SerializeField] GameObject controlsPanel;
    [SerializeField] bool holdToShow = true;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (holdToShow)
        {
            bool show = kb.tabKey.isPressed;
            if (controlsPanel.activeSelf != show) controlsPanel.SetActive(show);
        }
        else if (kb.tabKey.wasPressedThisFrame)
        {
            controlsPanel.SetActive(!controlsPanel.activeSelf);
        }
    }
}