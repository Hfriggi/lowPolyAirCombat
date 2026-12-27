using System;
using UnityEngine;

namespace LowPolyAirCombat
{
    public sealed class FlightSound : MonoBehaviour
    {
        [SerializeField] private FlightAircraft aircraft;
        private AudioSource engine, wind, wheels;
        private AudioClip gearSound, touchdown;
        private bool gearDown;
        private int landings;

        public void Configure(FlightAircraft plane) => aircraft = plane;

        private void Start()
        {
            engine = Loop("Turbina", Synthesize("Motor", 2f, 901, 64f, 0.27f, false));
            wind = Loop("Vento", Synthesize("Vento", 2f, 535, 0f, 0.37f, false));
            wheels = Loop("Rolagem", Synthesize("Rodas", 2f, 198, 26f, 0.54f, false));
            gearSound = Synthesize("Trem", 0.42f, 135, 103f, 0.28f, true);
            touchdown = Synthesize("Toque", 0.31f, 163, 52f, 0.44f, true);
            SyncEvents();
        }

        public void SyncEvents()
        {
            gearDown = aircraft.GearDown;
            landings = aircraft.Landings;
        }

        private AudioSource Loop(string sourceName, AudioClip clip)
        {
            var source = new GameObject(sourceName).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.spatialBlend = 0f;
            source.Play();
            return source;
        }

        private void Update()
        {
            float blend = 1f - Mathf.Exp(-6f * Time.deltaTime);
            float speed = aircraft.Speed;
            float power = aircraft.Throttle;
            bool active = !aircraft.Crashed;
            engine.pitch = Mathf.Lerp(engine.pitch, Mathf.Lerp(0.67f, 1.46f, power), blend);
            engine.volume = Mathf.Lerp(engine.volume, active ? Mathf.Lerp(0.18f, 0.61f, power) : 0f, blend);
            wind.volume = Mathf.Lerp(wind.volume, active && !aircraft.Grounded ? Mathf.InverseLerp(30f, 155f, speed) * 0.26f : 0f, blend);
            wheels.volume = Mathf.Lerp(wheels.volume, active && aircraft.Grounded ? Mathf.InverseLerp(1.5f, 45f, speed) * 0.28f : 0f, blend);
            if (!AudioListener.pause)
            {
                if (gearDown != aircraft.GearDown)
                    engine.PlayOneShot(gearSound, 0.52f);
                if (aircraft.Landings > landings)
                    engine.PlayOneShot(touchdown, 0.76f);
            }
            SyncEvents();
        }

        private void OnDestroy()
        {
            if (engine) Destroy(engine.clip);
            if (wind) Destroy(wind.clip);
            if (wheels) Destroy(wheels.clip);
            if (gearSound) Destroy(gearSound);
            if (touchdown) Destroy(touchdown);
        }

        private static AudioClip Synthesize(string name, float seconds, int seed, float frequency, float grit, bool transient)
        {
            const int sampleRate = 24000;
            int count = Mathf.RoundToInt(seconds * sampleRate);
            var samples = new float[count];
            var random = new System.Random(seed);
            float low = 0f;
            float slower = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.12f;
                slower += (low - slower) * 0.015f;
                float phase = t * frequency * 2f * Mathf.PI;
                float tone = frequency > 0f
                    ? 0.14f * Mathf.Sin(phase) + 0.076f * Mathf.Sin(phase * 2f) + 0.052f * Mathf.Sin(phase * 5f)
                    : 0f;
                float sample = tone * (0.82f + 0.18f * Mathf.Cos(t * 7f * Mathf.PI))
                               + (low * 0.62f + slower * 0.66f + noise * 0.14f) * grit;
                float envelope = transient ? Mathf.Min(1f, t * 175f) * Mathf.Exp(-t * 10f) : 1f;
                samples[i] = sample * envelope;
            }
            if (!transient)
            {
                const int crossfade = 120;
                for (int i = 0; i < crossfade; i++)
                    samples[count - crossfade + i] = Mathf.Lerp(samples[count - crossfade + i], samples[0],
                        Mathf.SmoothStep(0f, 1f, i / (crossfade - 1f)));
            }
            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
