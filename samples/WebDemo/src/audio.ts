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
  isMusicEnabled(): boolean;
  setMusicEnabled(enabled: boolean): void;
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

const MUSIC_BAR_SECONDS = 6;
const MUSIC_VOLUME = 0.16;

// Calm four-bar progression (A minor add9 / Fmaj7 / Cmaj7 / G6/9), MIDI note numbers.
const MUSIC_CHORDS: readonly number[][] = [
  [45, 52, 60, 64, 71],
  [41, 48, 57, 60, 64],
  [48, 55, 60, 64, 71],
  [43, 50, 57, 62, 64],
];

const MUSIC_BELL_NOTES: readonly number[][] = [
  [76, 79, 83],
  [72, 76, 79],
  [76, 79, 84],
  [74, 79, 83],
];

const MUSIC_BELL_OFFSETS = [1.15, 2.95, 4.55];

function midiToFrequency(midi: number): number {
  return 440 * Math.pow(2, (midi - 69) / 12);
}

/**
 * Процедурный звук и спокойная фоновая музыка на WebAudio: никаких внешних файлов,
 * контекст создаётся лениво после первого жеста пользователя.
 */
export function createGameAudio(
  initialMuted: boolean,
  initialMusicEnabled = true,
): GameAudio {
  let muted = initialMuted;
  let musicEnabled = initialMusicEnabled;
  let context: AudioContext | null = null;
  let master: GainNode | null = null;
  let musicGain: GainNode | null = null;
  let musicFilter: BiquadFilterNode | null = null;
  let noiseBuffer: AudioBuffer | null = null;
  let musicTimer: number | null = null;
  let musicNextBarTime = 0;
  let musicBarIndex = 0;
  const musicOscillators = new Set<OscillatorNode>();

  function trackMusicOscillator(oscillator: OscillatorNode): void {
    musicOscillators.add(oscillator);
    oscillator.addEventListener('ended', () => {
      musicOscillators.delete(oscillator);
    });
  }

  function ensureContext(): AudioContext | null {
    if (!context && muted && !musicEnabled) {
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
        master.gain.value = muted ? 0 : 0.42;
        master.connect(context.destination);
        musicFilter = context.createBiquadFilter();
        musicFilter.type = 'lowpass';
        musicFilter.frequency.value = 760;
        musicFilter.Q.value = 0.45;
        musicGain = context.createGain();
        musicGain.gain.value = 0.0001;
        musicGain.connect(context.destination);
        musicFilter.connect(musicGain);
      } catch {
        context = null;
        master = null;
        musicGain = null;
        musicFilter = null;
        return null;
      }
    }
    if (context.state === 'suspended') {
      void context.resume().catch(() => undefined);
    }
    if (musicEnabled && musicTimer === null) {
      startMusic();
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

  function scheduleMusicBar(audio: AudioContext, startTime: number, barIndex: number): void {
    const filter = musicFilter;
    const output = musicGain;
    if (!filter || !output) {
      return;
    }
    const chord = MUSIC_CHORDS[barIndex % MUSIC_CHORDS.length];
    for (let index = 0; index < chord.length; index += 1) {
      const oscillator = audio.createOscillator();
      oscillator.type = index % 2 === 0 ? 'sine' : 'triangle';
      oscillator.frequency.setValueAtTime(midiToFrequency(chord[index]), startTime);
      oscillator.detune.setValueAtTime(index % 2 === 0 ? 3 : -3, startTime);
      const envelope = audio.createGain();
      const peak = index === 0 ? 0.05 : 0.032;
      const attackEnd = startTime + 2.2;
      const releaseStart = startTime + Math.max(2.3, MUSIC_BAR_SECONDS - 2.3);
      envelope.gain.setValueAtTime(0.0001, startTime);
      envelope.gain.linearRampToValueAtTime(peak, attackEnd);
      envelope.gain.setValueAtTime(peak, releaseStart);
      envelope.gain.linearRampToValueAtTime(0.0001, startTime + MUSIC_BAR_SECONDS + 0.6);
      oscillator.connect(envelope);
      envelope.connect(filter);
      trackMusicOscillator(oscillator);
      oscillator.start(startTime);
      oscillator.stop(startTime + MUSIC_BAR_SECONDS + 0.7);
    }

    const bells = MUSIC_BELL_NOTES[barIndex % MUSIC_BELL_NOTES.length];
    for (let index = 0; index < bells.length; index += 1) {
      const time = startTime + MUSIC_BELL_OFFSETS[index] + ((barIndex + index) % 2) * 0.08;
      if (time < audio.currentTime) {
        continue;
      }
      const oscillator = audio.createOscillator();
      oscillator.type = 'sine';
      oscillator.frequency.setValueAtTime(midiToFrequency(bells[index]), time);
      const envelope = audio.createGain();
      envelope.gain.setValueAtTime(0.0001, time);
      envelope.gain.linearRampToValueAtTime(0.022, time + 0.08);
      envelope.gain.exponentialRampToValueAtTime(0.0001, time + 2.6);
      oscillator.connect(envelope);
      envelope.connect(output);
      trackMusicOscillator(oscillator);
      oscillator.start(time);
      oscillator.stop(time + 2.7);
    }
  }

  function scheduleMusic(): void {
    if (!musicEnabled || !context || !musicFilter || !musicGain) {
      return;
    }
    const audio = context;
    const now = audio.currentTime;
    if (musicNextBarTime < now - 1.5) {
      musicNextBarTime = now + 0.15;
    }
    let guard = 0;
    while (musicNextBarTime < now + 1.5 && guard < 3) {
      scheduleMusicBar(audio, musicNextBarTime, musicBarIndex);
      musicBarIndex += 1;
      musicNextBarTime += MUSIC_BAR_SECONDS;
      guard += 1;
    }
  }

  function startMusic(): void {
    if (!musicEnabled || !context || !musicGain || musicTimer !== null) {
      return;
    }
    const now = context.currentTime;
    musicGain.gain.cancelScheduledValues(now);
    musicGain.gain.setTargetAtTime(MUSIC_VOLUME, now, 0.5);
    musicNextBarTime = now + 0.15;
    scheduleMusic();
    musicTimer = window.setInterval(scheduleMusic, 450);
  }

  function stopMusic(): void {
    if (musicTimer !== null) {
      window.clearInterval(musicTimer);
      musicTimer = null;
    }
    if (context && musicGain) {
      const now = context.currentTime;
      musicGain.gain.cancelScheduledValues(now);
      musicGain.gain.setTargetAtTime(0, now, 0.18);
      const stopAt = now + 0.4;
      for (const oscillator of musicOscillators) {
        try {
          oscillator.stop(stopAt);
        } catch {
          // Oscillator may already have stopped.
        }
      }
      musicOscillators.clear();
    }
  }

  function play(name: SoundName): void {
    if (muted) {
      return;
    }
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
    isMusicEnabled: () => musicEnabled,
    setMusicEnabled(nextEnabled: boolean): void {
      if (musicEnabled === nextEnabled) {
        return;
      }
      musicEnabled = nextEnabled;
      if (musicEnabled) {
        ensureContext();
        startMusic();
      } else {
        stopMusic();
      }
    },
    unlock(): void {
      ensureContext();
    },
    play,
  };
}
