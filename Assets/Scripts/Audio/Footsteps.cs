using System.Collections.Generic;
using MoreMountains.Feedbacks;
using UnityEngine;

public class Footsteps : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private MMF_Player[] surfaces;

    private readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>();
    private Animator animator;

    private void Awake()
    {
        animator = player != null ? player.Animator : GetComponent<Animator>();
    }

    public void Step(AnimationEvent e)
    {
        if (player != null && !player.Grounded || surfaces.Length == 0) return;
        AnimatorClipInfo info = e.animatorClipInfo;
        if (info.clip != null && info.clip.isLooping)
        {
            int layer = e.intParameter;
            if (layer > 0 && animator.GetLayerWeight(layer) < 0.5f) return;
            if (info.weight < Dominant(layer) - 0.01f) return;
        }
        MMF_Player surface = surfaces[Mathf.Clamp(Surface(), 0, surfaces.Length - 1)];
        if (surface != null) surface.PlayFeedbacks();
    }

    private float Dominant(int layer)
    {
        float best = 0f;
        animator.GetCurrentAnimatorClipInfo(layer, clips);
        foreach (AnimatorClipInfo c in clips) best = Mathf.Max(best, c.weight);
        animator.GetNextAnimatorClipInfo(layer, clips);
        foreach (AnimatorClipInfo c in clips) best = Mathf.Max(best, c.weight);
        return best;
    }

    private int Surface()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null) return 0;
        TerrainData data = terrain.terrainData;
        Vector3 local = transform.position - terrain.transform.position;
        int x = Mathf.Clamp(Mathf.FloorToInt(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
        float[,,] mix = data.GetAlphamaps(x, z, 1, 1);
        int best = 0;
        for (int i = 1; i < mix.GetLength(2); i++)
            if (mix[0, 0, i] > mix[0, 0, best]) best = i;
        return best;
    }
}
