using UnityEngine;

namespace DartsMR
{
    internal sealed class DartsFeedback : MonoBehaviour
    {
        internal enum Cue { Grab, Hit, Miss, NextRound, Finished }

        private readonly AudioClip[] clips = new AudioClip[5];
        private AudioSource source;
        private readonly float[] vibrationUntil = new float[2];
        private static readonly OVRInput.Controller[] Controllers = { OVRInput.Controller.LTouch, OVRInput.Controller.RTouch };

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            clips[(int)Cue.Grab] = MakeClip("Grab", 0.06f, 450f, 540f);
            clips[(int)Cue.Hit] = MakeClip("Hit", 0.13f, 700f, 970f);
            clips[(int)Cue.Miss] = MakeClip("Miss", 0.16f, 380f, 190f);
            clips[(int)Cue.NextRound] = MakeClip("Next round", 0.25f, 550f, 1100f);
            clips[(int)Cue.Finished] = MakeClip("Finished", 0.34f, 550f, 250f);
        }

        internal void Play(Cue cue, DartThrowSettings settings, MrHandInput hand = null)
        {
            if (settings.soundVolume > 0f)
                source.PlayOneShot(clips[(int)cue], settings.soundVolume);
            if (hand == null || !hand.Tracked || settings.hapticStrength <= 0f)
                return;
            int side = hand.IsLeft ? 0 : 1;
            bool hit = cue == Cue.Hit;
            OVRInput.SetControllerVibration(0.65f, settings.hapticStrength * (hit ? 0.85f : 0.4f), Controllers[side]);
            vibrationUntil[side] = Time.unscaledTime + (hit ? 0.11f : 0.055f);
        }

        private void Update()
        {
            for (int i = 0; i < vibrationUntil.Length; i++)
                if (vibrationUntil[i] != 0f && Time.unscaledTime >= vibrationUntil[i])
                    StopVibration(i);
        }

        private void StopVibration(int side)
        {
            if (vibrationUntil[side] == 0f) return;
            vibrationUntil[side] = 0f;
            if (OVRManager.isHmdPresent)
                OVRInput.SetControllerVibration(0f, 0f, Controllers[side]);
        }

        private void OnDisable()
        {
            StopVibration(0);
            StopVibration(1);
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in clips)
                if (clip != null) Destroy(clip);
        }

        private static AudioClip MakeClip(string label, float duration, float startFrequency, float endFrequency)
        {
            const int sampleRate = 32000;
            var samples = new float[Mathf.RoundToInt(duration * sampleRate)];
            float phase = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float fraction = i / (float)(samples.Length - 1);
                phase += Mathf.Lerp(startFrequency, endFrequency, fraction) * (2f * Mathf.PI / sampleRate);
                float envelope = Mathf.Min(1f, i / (0.008f * sampleRate)) * (1f - fraction) * (1f - fraction);
                samples[i] = 0.3f * envelope * Mathf.Sin(phase);
            }
            AudioClip clip = AudioClip.Create(label, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
