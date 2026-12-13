using UnityEngine;

public sealed class TripleSlashBurst : SlashSparkBurst
{
    [Header("First and Second Slash")]
    [SerializeField, Range(0, 64)] private int openingCount = 6;
    [SerializeField] private Vector2 openingSize = new(0.80f, 1.10f);
    [SerializeField] private Vector2 openingLifetime = new(0.40f, 0.56f);
    [SerializeField] private Color openingColor = new(1f, 0.83f, 0.76f);

    [Header("Last Slash")]
    [SerializeField, Range(0, 64)] private int finisherCount = 11;
    [SerializeField] private Vector2 finisherSize = new(1.30f, 1.70f);
    [SerializeField] private Vector2 finisherLifetime = new(0.64f, 0.88f);
    [SerializeField] private Color finisherColor = new(1f, 0.28f, 0.18f);

    internal override void Play(Transform slashRoot, float facing, bool isFinisher)
    {
        if (!isActiveAndEnabled) return;

        int count = isFinisher ? finisherCount : openingCount;
        if (count <= 0) return;

        ParticleSystem particles = GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (facing < 0f)
        {
            Vector3 offset = transform.localPosition;
            offset.x = -offset.x;
            transform.localPosition = offset;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.rotation = (Quaternion.AngleAxis(180f, Vector3.up) * Quaternion.Euler(shape.rotation)).eulerAngles;
        }

        ParticleSystem.MainModule main = particles.main;
        Vector2 size = isFinisher ? finisherSize : openingSize;
        Vector2 lifetime = isFinisher ? finisherLifetime : openingLifetime;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startColor = isFinisher ? finisherColor : openingColor;

        DetachVisual(slashRoot, main);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        particles.Play(true);
    }

    protected override void Reset()
    {
        base.Reset();

        ParticleSystem particles = GetComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.startSize = new ParticleSystem.MinMaxCurve(openingSize.x, openingSize.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(openingLifetime.x, openingLifetime.y);
        main.startColor = openingColor;
        main.maxParticles = 64;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)openingCount) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.14f;
        shape.angle = 18f;
        shape.rotation = new Vector3(0f, 90f, 0f);
    }
}
