using UnityEngine;
using UnityEngine.UI;

public class GridMapUIController : MonoBehaviour
{
    public GridMapRenderer mapRenderer;

    public InputField inputRedX;
    public InputField inputRedY;
    public InputField inputGreenX;
    public InputField inputGreenY;

    public Button refreshButton;
    public Text statusText;

    void Start()
    {
        refreshButton.onClick.AddListener(OnRefreshClicked);
    }

    private void OnRefreshClicked()
    {
        int redX, redY, greenX, greenY;   // <-- Must be at the top

        if (mapRenderer == null)
        {
            statusText.text = "Map renderer not assigned.";
            return;
        }

        bool okRedX = int.TryParse(inputRedX.text, out redX);
        bool okRedY = int.TryParse(inputRedY.text, out redY);
        bool okGreenX = int.TryParse(inputGreenX.text, out greenX);
        bool okGreenY = int.TryParse(inputGreenY.text, out greenY);

        if (!okRedX || !okRedY || !okGreenX || !okGreenY)
        {
            statusText.text = "Invalid input.";
            return;
        }

        if (mapRenderer.IsWall(redX, redY) || mapRenderer.IsWall(greenX, greenY))
        {
            statusText.text = "Invalid: coordinate is a wall.";
            return;
        }

        bool hasPath = mapRenderer.SetTargets(redX, redY, greenX, greenY);

        if (hasPath)
            statusText.text = "Path found and displayed.";
        else
            statusText.text = "No valid path between coordinates.";
    }
}
