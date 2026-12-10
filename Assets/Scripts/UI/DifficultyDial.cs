using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DifficultyDial : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private GameFlow flow;
    [SerializeField] private Image image;
    [SerializeField] private Sprite[] cold;
    [SerializeField] private Sprite[] hot;
    [SerializeField] private MMF_Player hover;
    [SerializeField] private MMF_Player click;

    private bool over;

    private void OnEnable()
    {
        flow.DifficultyChanged += Show;
        Show();
    }

    private void Start()
    {
        Show();
    }

    private void OnDisable()
    {
        flow.DifficultyChanged -= Show;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        over = true;
        if (hover != null) hover.PlayFeedbacks();
        Show();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        over = false;
        Show();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(image.rectTransform, eventData.position, eventData.pressEventCamera, out Vector2 local);
        Step(local.x < image.rectTransform.rect.center.x ? -1 : 1);
    }

    public void Step(int direction)
    {
        if (click != null) click.PlayFeedbacks();
        flow.SetDifficulty(flow.Difficulty + direction);
    }

    private void Show()
    {
        image.sprite = (over ? hot : cold)[flow.Difficulty];
    }
}
