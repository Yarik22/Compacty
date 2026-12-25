export type SoundName =
  | 'click'
  | 'toggle'
  | 'select'
  | 'place'
  | 'error'
  | 'undo'
  | 'delete'
  | 'finish';

export interface GameAudio {
  isMuted(): boolean;
  setMuted(muted: boolean): void;
  unlock(): void;
  play(name: SoundName): void;
}

interface ToneOptions {
  type?: OscillatorType;
  gain?: number;
  delay?: number;
  endFrequency?: number;
}

interface NoiseOptions {
  gain?: number;
  delay?: number;
  duration?: number;
  filterType?: BiquadFilterType;
  frequency?: number;
  q?: number;
}

/**
 * Процедурный звук на WebAudio: никаких внешних файлов, контекст создаётся
 * лениво после первого жеста пользователя.
 */
export function createGameAudio(initialMuted: boolean): GameAudio {
  let muted = initialMuted;
  let context: AudioContext | null = null;
  let master: GainNode | null = null;
  let noiseBuffer: AudioBuffer | null = null;

  function ensureContext(): AudioContext | null {
    if (muted) {
      return null;
    }
    if (!context) {
      const AudioContextCtor = window.AudioContext;
      if (!AudioContextCtor) {
        return null;
      }
      try {
        context = new AudioContextCtor();
        master = context.createGain();
        master.gain.value = 0.42;
        master.connect(context.destination);
      } catch {
        context = null;
        master = null;
        return null;
      }
    }
    if (context.state === 'suspended') {
      void context.resume().catch(() => undefined);
    }
    return context;
  }

  function getNoiseBuffer(audio: AudioContext): AudioBuffer {
    if (!noiseBuffer) {
      const length = Math.max(1, Math.floor(audio.sampleRate * 0.35));
      noiseBuffer = audio.createBuffer(1, length, audio.sampleRate);
      const data = noiseBuffer.getChannelData(0);
      let seed = 0x1f123bb5;
      for (let index = 0; index < length; index += 1) {
        seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
        data[index] = (seed / 4294967296) * 2 - 1;
      }
    }
    return noiseBuffer;
  }

  function playTone(
    audio: AudioContext,
    output: GainNode,
    frequency: number,
    duration: number,
    options: ToneOptions = {},
  ): void {
    const now = audio.currentTime + (options.delay ?? 0);
    const oscillator = audio.createOscillator();
    const envelope = audio.createGain();
    const gain = options.gain ?? 0.08;
    oscillator.type = options.type ?? 'sine';
    oscillator.frequency.setValueAtTime(Math.max(20, frequency), now);
    if (options.endFrequency !== undefined) {
      oscillator.frequency.exponentialRampToValueAtTime(
        Math.max(20, options.endFrequency),
        now + duration,
      );
    }
    envelope.gain.setValueAtTime(0.0001, now);
    envelope.gain.exponentialRampToValueAtTime(Math.max(0.0002, gain), now + 0.008);
    envelope.gain.exponentialRampToValueAtTime(0.0001, now + duration);
    oscillator.connect(envelope);
    envelope.connect(output);
    oscillator.start(now);
    oscillator.stop(now + duration + 0.02);
  }

  function playNoise(
    audio: AudioContext,
    output: GainNode,
    options: NoiseOptions = {},
  ): void {
    const now = audio.currentTime + (options.delay ?? 0);
    const duration = options.duration ?? 0.08;
    const source = audio.createBufferSource();
    source.buffer = getNoiseBuffer(audio);
    const filter = audio.createBiquadFilter();
    filter.type = options.filterType ?? 'bandpass';
    filter.frequency.value = options.frequency ?? 900;
    filter.Q.value = options.q ?? 0.8;
    const envelope = audio.createGain();
    const gain = options.gain ?? 0.05;
    envelope.gain.setValueAtTime(0.0001, now);
    envelope.gain.exponentialRampToValueAtTime(Math.max(0.0002, gain), now + 0.006);
    envelope.gain.exponentialRampToValueAtTime(0.0001, now + duration);
    source.connect(filter);
    filter.connect(envelope);
    envelope.connect(output);
    source.start(now);
    source.stop(now + duration + 0.02);
  }

  function play(name: SoundName): void {
    const audio = ensureContext();
    if (!audio || !master) {
      return;
    }
    switch (name) {
      case 'click':
        playTone(audio, master, 680, 0.035, { type: 'triangle', gain: 0.025, endFrequency: 760 });
        break;
      case 'toggle':
        playTone(audio, master, 430, 0.07, { type: 'triangle', gain: 0.045, endFrequency: 640 });
        break;
      case 'select':
        playTone(audio, master, 520, 0.055, { type: 'sine', gain: 0.05, endFrequency: 640 });
        break;
      case 'place':
        playTone(audio, master, 165, 0.14, { type: 'sine', gain: 0.16, endFrequency: 72 });
        playNoise(audio, master, {
          duration: 0.055,
          gain: 0.07,
          filterType: 'lowpass',
          frequency: 520,
        });
        playTone(audio, master, 920, 0.025, { type: 'triangle', gain: 0.025 });
        break;
      case 'error':
        playTone(audio, master, 185, 0.075, { type: 'triangle', gain: 0.065 });
        playTone(audio, master, 145, 0.095, { type: 'triangle', gain: 0.055, delay: 0.075 });
        break;
      case 'undo':
        playTone(audio, master, 360, 0.11, { type: 'sine', gain: 0.07, endFrequency: 235 });
        break;
      case 'delete':
        playNoise(audio, master, {
          duration: 0.09,
          gain: 0.075,
          filterType: 'bandpass',
          frequency: 1400,
          q: 0.65,
        });
        playTone(audio, master, 135, 0.1, { type: 'sine', gain: 0.075, endFrequency: 85 });
        break;
      case 'finish': {
        const notes = [523.25, 659.25, 783.99, 1046.5];
        notes.forEach((frequency, index) => {
          playTone(audio, master!, frequency, 0.24, {
            type: 'triangle',
            gain: 0.055,
            delay: index * 0.095,
          });
        });
        break;
      }
    }
  }

  return {
    isMuted: () => muted,
    setMuted(nextMuted: boolean): void {
      muted = nextMuted;
      if (master && context) {
        master.gain.setTargetAtTime(muted ? 0 : 0.42, context.currentTime, 0.02);
      }
    },
    unlock(): void {
      ensureContext();
    },
    play,
  };
}
