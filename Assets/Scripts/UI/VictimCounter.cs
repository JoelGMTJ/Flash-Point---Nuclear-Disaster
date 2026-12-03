using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

// Contador de víctimas rescatadas y perdidas (reglas: se gana con 7 rescatadas, se pierde con 4 muertas).
// Se actualiza solo con los eventos de PointsOfInterestBoard (RescueVictim / LoseVictim).
// Si el servidor manda los totales, usa SetCounts(rescatadas, perdidas) y esos mandan.
public class VictimCounter : MonoBehaviour
{
    public static VictimCounter Instance { get; private set; }

    [Header("Reglas")]
    [SerializeField, Min(1)] private int rescuedToWin = 7;
    [SerializeField, Min(1)] private int lostToLose = 4;

    [Header("Textos")]
    [SerializeField] private TMP_Text rescuedText;
    [SerializeField] private TMP_Text lostText;

    [Header("Conteo")]
    [SerializeField, Min(0)] private int rescued;
    [SerializeField, Min(0)] private int lost;

    [Header("Eventos")]
    public UnityEvent onWin;   // se rescató a la última víctima necesaria
    public UnityEvent onLose;  // murió la última víctima permitida

    public int Rescued => rescued;
    public int Lost => lost;
    public int RescuedToWin => rescuedToWin;
    public int LostToLose => lostToLose;
    public bool Won => rescued >= rescuedToWin;
    public bool LostGame => lost >= lostToLose;

    public void Setup(TMP_Text rescuedLabel, TMP_Text lostLabel)
    {
        rescuedText = rescuedLabel;
        lostText = lostLabel;
        Refresh();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un VictimCounter en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
        Refresh();
    }

    private void Start()
    {
        PointsOfInterestBoard board = PointsOfInterestBoard.Instance;
        if (board == null) return;
        board.onVictimRescued.AddListener(AddRescued);
        board.onVictimLost.AddListener(AddLost);
    }

    private void OnDestroy()
    {
        PointsOfInterestBoard board = PointsOfInterestBoard.Instance;
        if (board != null)
        {
            board.onVictimRescued.RemoveListener(AddRescued);
            board.onVictimLost.RemoveListener(AddLost);
        }
        if (Instance == this) Instance = null;
    }

    public void AddRescued() => SetCounts(rescued + 1, lost);
    public void AddLost() => SetCounts(rescued, lost + 1);
    public void ResetCounts() => SetCounts(0, 0);

    public void SetCounts(int rescuedCount, int lostCount)
    {
        bool wasWon = Won, wasLost = LostGame;
        bool rescuedChanged = rescuedCount != rescued, lostChanged = lostCount != lost;
        rescued = Mathf.Max(0, rescuedCount);
        lost = Mathf.Max(0, lostCount);
        Refresh();

        if (rescuedChanged) Pop(rescuedText);
        if (lostChanged) Pop(lostText);
        if (Won && !wasWon) onWin?.Invoke();
        if (LostGame && !wasLost) onLose?.Invoke();
    }

    private void Refresh()
    {
        if (rescuedText != null) rescuedText.text = $"{rescued}/{rescuedToWin}";
        if (lostText != null) lostText.text = $"{lost}/{lostToLose}";
    }

    private void Pop(TMP_Text text)
    {
        if (text != null && isActiveAndEnabled && Application.isPlaying) StartCoroutine(PopRoutine(text.rectTransform));
    }

    private IEnumerator PopRoutine(RectTransform t)
    {
        const float time = 0.3f;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            t.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(e / time * Mathf.PI));
            yield return null;
        }
        t.localScale = Vector3.one;
    }

#if UNITY_EDITOR
    private void OnValidate() => Refresh();
#endif

    [ContextMenu("Probar: +1 rescatada")] private void TestRescued() => AddRescued();
    [ContextMenu("Probar: +1 perdida")] private void TestLost() => AddLost();
    [ContextMenu("Reiniciar")] private void TestReset() => ResetCounts();
}
