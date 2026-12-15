using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class QReleaseFanEmitter : MonoBehaviour
{
    internal void Play(ParticleSystem particles, ParticleSystem.EmitParams[] sparks,
        int openingCount, float emissionDuration, float longestLifetime)
    {
        StartCoroutine(Emit(particles, sparks, openingCount, emissionDuration, longestLifetime));
    }

    private IEnumerator Emit(ParticleSystem particles, ParticleSystem.EmitParams[] sparks,
        int openingCount, float emissionDuration, float longestLifetime)
    {
        float startTime = Time.time;
        int trailingCount = sparks.Length - openingCount;
        float interval = trailingCount > 0 ? emissionDuration / trailingCount : 0f;
        for (int i = 0; i < sparks.Length; i++)
        {
            float delay = i < openingCount ? 0f : (i - openingCount + Random.Range(0.15f, 1f)) * interval;
            float emissionTime = startTime + delay;
            while (Time.time < emissionTime) yield return null;
            particles.Emit(sparks[i], 1);
        }

        Destroy(gameObject, longestLifetime + 0.05f);
    }
}
