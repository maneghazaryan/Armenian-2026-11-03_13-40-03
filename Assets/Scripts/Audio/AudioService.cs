using System.Collections.Generic;
using UnityEngine;

namespace Aib.Audio
{
    /// <summary>Plays bundled clips from Resources/Audio (l_*.mp3 letters, w_*.mp3 words, fx_*.wav interface sounds).</summary>
    public class AudioService : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>();
        AudioSource _source;
        AudioSource _effects; // separate, so a sound effect doesn't cut a spoken word off

        /// <summary>Interface sounds on or off; letters and words are always played.</summary>
        public bool EffectsOn { get; set; } = true;

        void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _effects = gameObject.AddComponent<AudioSource>();
            _effects.volume = 0.6f;
        }

        /// <summary>Interface sound from Tools/gen_sounds.py: pop, right, combo, wrong, star, done.</summary>
        public void Effect(string name)
        {
            if (!EffectsOn) return;
            var clip = Get("fx_" + name);
            if (clip != null) _effects.PlayOneShot(clip);
        }

        AudioClip Get(string id)
        {
            if (!_cache.TryGetValue(id, out var clip))
                _cache[id] = clip = Resources.Load<AudioClip>("Audio/" + id);
            return clip;
        }

        public bool Has(string id) => Get(id) != null;

        public void Play(string id)
        {
            var clip = Get(id);
            if (clip == null) return;
            _source.Stop();
            _source.PlayOneShot(clip);
        }
    }
}
