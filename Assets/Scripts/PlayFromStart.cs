using UnityEngine;

public class PlayFromStart : MonoBehaviour
{
    public void Play()
    {
        GetComponent<Animator>().Play(0, 0, 0f);
    }
}