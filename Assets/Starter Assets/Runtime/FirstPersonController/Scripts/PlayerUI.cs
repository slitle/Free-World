using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class PlayerUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController playerController;
    [SerializeField] private Text speedText;
    [SerializeField] private Text walkModeText;

    [Header("Walk Mode Message")]
    [SerializeField] private float messageDuration = 2f;
    [SerializeField] private float fadeDuration = 0.3f;

    private CanvasGroup walkCanvasGroup;
    private Coroutine messageCoroutine;

    private void Awake()
    {
        if (walkModeText == null || speedText == null || playerController == null)
        {
            Debug.LogError("PlayerUI: Missing Inspector references!", this);
            enabled = false;
            return;
        }
        walkCanvasGroup = walkModeText.gameObject
            .GetComponent<CanvasGroup>();

        if (walkCanvasGroup == null)
            walkCanvasGroup = walkModeText.gameObject
                .AddComponent<CanvasGroup>();

        walkCanvasGroup.alpha = 0f;

    }

    private void Update()
    {
        UpdateSpeed();
    }

    private void UpdateSpeed()
    {
        Vector3 velocity = playerController.velocity;

        velocity.y = 0f;

        float speed = velocity.magnitude;

        speedText.text = $"SPEED: {speed:0.0} m/s";
    }

    public void ShowWalkModeMessage(bool walkMode)
    {
        if (messageCoroutine != null)
            StopCoroutine(messageCoroutine);

        string message = walkMode
            ? "WALK MODE ON"
            : "WALK MODE OFF";

        walkModeText.text = message;

        messageCoroutine = StartCoroutine(
            ShowMessageRoutine()
        );
    }

    private IEnumerator ShowMessageRoutine()
    {
        yield return Fade(0f, 1f);

        yield return new WaitForSeconds(
            Mathf.Max(0f, messageDuration - fadeDuration * 2f)
        );

        yield return Fade(1f, 0f);

        messageCoroutine = null;
    }

    private IEnumerator Fade(float start, float end)
    {
        float timer = 0f;

        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;

            walkCanvasGroup.alpha = Mathf.Lerp(
                start,
                end,
                timer / fadeDuration
            );

            yield return null;
        }

        walkCanvasGroup.alpha = end;
    }
}
