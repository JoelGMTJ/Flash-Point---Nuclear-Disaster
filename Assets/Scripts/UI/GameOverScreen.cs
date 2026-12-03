using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Pantalla de fin de partida: "¡Ganaste!" o "Perdiste", por qué, y un botón para volver a jugar.
// Aparece sola cuando el servidor avisa que se acabó la partida (ServerStateApplier.onGameOver).
// Sin servidor también reacciona al contador de víctimas y al colapso de la casa.
public class GameOverScreen : MonoBehaviour
{
    [Header("Partes")]
    [SerializeField] private CanvasGroup group;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text reasonText;
    [SerializeField] private Button playAgainButton;

    [Header("Textos")]
    [SerializeField] private string winTitle = "¡Ganaste!";
    [SerializeField] private string loseTitle = "Perdiste";
    [SerializeField] private string rescuedReason = "Rescataste a 7 víctimas de la casa contaminada.";
    [SerializeField] private string victimsLostReason = "Murieron 4 víctimas por la radiación.";
    [SerializeField] private string collapseReason = "La casa colapsó por los daños de la radiación.";

    [Header("Colores")]
    [SerializeField] private Color winColor = new Color(0.29f, 0.68f, 0.36f, 1f);
    [SerializeField] private Color loseColor = new Color(0.84f, 0.23f, 0.23f, 1f);

    [SerializeField, Min(0.01f)] private float fadeTime = 0.4f;

    private bool shown;

    public bool Shown => shown;

    public void Setup(CanvasGroup canvasGroup, TMP_Text titleText, TMP_Text reason, Button button)
    {
        group = canvasGroup;
        title = titleText;
        reasonText = reason;
        playAgainButton = button;
    }

    private void Awake()
    {
        SetVisible(false, instant: true);
        if (playAgainButton != null) playAgainButton.onClick.AddListener(PlayAgain);
    }

    private void Start()
    {
        var applier = FindFirstObjectByType<ServerStateApplier>();
        if (applier != null) applier.onGameOver.AddListener(Show);

        // Con servidor, solo él decide cuándo y por qué se acaba (si la casa llega a 24 en el mismo
        // turno en que muere la 4.ª víctima, el servidor dice "víctimas", no "colapso")
        bool hasServer = FindFirstObjectByType<ServerConnection>() != null;
        if (hasServer) return;
        if (VictimCounter.Instance != null)
        {
            VictimCounter.Instance.onWin.AddListener(() => Show("win", "rescued"));
            VictimCounter.Instance.onLose.AddListener(() => Show("lose", "victims_lost"));
        }
        if (HouseHealth.Instance != null) HouseHealth.Instance.onCollapsed.AddListener(() => Show("lose", "collapse"));
    }

    // result: "win" o "lose". reason: "rescued", "victims_lost" o "collapse" (como el servidor)
    public void Show(string result, string reason)
    {
        if (shown) return;
        bool win = result == "win";
        if (title != null)
        {
            title.text = win ? winTitle : loseTitle;
            title.color = win ? winColor : loseColor;
        }
        if (reasonText != null) reasonText.text = ReasonText(reason, win);
        SetVisible(true, instant: false);
    }

    private string ReasonText(string reason, bool win)
    {
        switch (reason)
        {
            case "rescued": return rescuedReason;
            case "victims_lost": return victimsLostReason;
            case "collapse": return collapseReason;
            default: return win ? rescuedReason : "";
        }
    }

    public void Hide() => SetVisible(false, instant: false);

    // Botón "Volver a jugar": partida nueva en el servidor
    public void PlayAgain()
    {
        Hide();
        var connection = FindFirstObjectByType<ServerConnection>();
        if (connection != null) connection.StartGame();
        else UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex); // sin servidor: reinicia la escena
    }

    private void SetVisible(bool visible, bool instant)
    {
        shown = visible;
        if (group == null) return;
        group.interactable = visible;
        group.blocksRaycasts = visible;
        StopAllCoroutines();
        if (instant || !isActiveAndEnabled) group.alpha = visible ? 1f : 0f;
        else StartCoroutine(Fade(visible ? 1f : 0f));
    }

    private IEnumerator Fade(float target)
    {
        float start = group.alpha;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(start, target, t / fadeTime);
            yield return null;
        }
        group.alpha = target;
    }

    [ContextMenu("Probar: ganaste")] private void TestWin() => Show("win", "rescued");
    [ContextMenu("Probar: perdiste (víctimas)")] private void TestLostVictims() => Show("lose", "victims_lost");
    [ContextMenu("Probar: perdiste (colapso)")] private void TestCollapse() => Show("lose", "collapse");
    [ContextMenu("Ocultar")] private void TestHide() { shown = false; SetVisible(false, instant: true); }
}
