using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class QReleaseFanEmitter : MonoBehaviour
{
    internal void Play(ParticleSystem particles, ParticleSystem.EmitParams[] sparks,
        float emissionDuration, float longestLifetime)
    {
        StartCoroutine(Emit(particles, sparks, emissionDuration, longestLifetime));
    }

    private IEnumerator Emit(ParticleSystem particles, ParticleSystem.EmitParams[] sparks,
        float emissionDuration, float longestLifetime)
    {
        float startTime = Time.time;
        float interval = sparks.Length > 1 ? emissionDuration / (sparks.Length - 1) : 0f;
        for (int i = 0; i < sparks.Length; i++)
        {
            float emissionTime = startTime + i * interval;
            while (Time.time < emissionTime) yield return null;
            particles.Emit(sparks[i], 1);
        }

        Destroy(gameObject, longestLifetime + 0.05f);
    }
}
