using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [SerializeField] GameObject controlsPanel;

    public void Play() => SceneManager.LoadScene(1);
    public void ShowControls(bool show) => controlsPanel.SetActive(show);
    public void Quit() => Application.Quit();
}