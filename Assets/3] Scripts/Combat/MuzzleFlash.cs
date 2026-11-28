using UnityEngine;

// Plays a quick frame-by-frame sprite animation for muzzle flashes and destroys itself when done
public class MuzzleFlash : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameDuration = 0.03f;

    private SpriteRenderer spriteRenderer;
    private int currentFrame;
    private float timer;

    /// <summary>Overrides the sprite frames used for the flash animation.</summary>
    public void SetFrames(Sprite[] spriteFrames)
    {
        frames = spriteFrames;
    }

    /// <summary>Grabs the SpriteRenderer and shows the first frame.</summary>
    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null && frames != null && frames.Length > 0)
        {
            spriteRenderer.sprite = frames[0];
        }
    }

    /// <summary>Steps through the frames over time and destroys the object at the end.</summary>
    private void Update()
    {
        if (frames == null || frames.Length == 0)
        {
            Destroy(gameObject);
            return;
        }

        timer += Time.deltaTime;
        if (timer >= frameDuration)
        {
            timer -= frameDuration;
            currentFrame++;

            if (currentFrame >= frames.Length)
            {
                Destroy(gameObject);
                return;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.sprite = frames[currentFrame];
            }
        }
    }
}
