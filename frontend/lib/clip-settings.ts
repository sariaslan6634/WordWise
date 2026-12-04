// Klip oynatıcı ayarları: Dinleme sayfası (clip-practice) ve kelime sayfasındaki klipler (word-clips) AYNI ayarları kullanır.
export const AUTO_NEXT_DELAY_MS = 2000;
export const LOOP_COUNT = 3;
export const SETTINGS_KEY = "wordwise-clip-settings";

export type Settings = {
  autoNext: boolean;
  loop: boolean;
  captions: boolean; // bizim altyazımız (varsayılan açık)
  sync: boolean; // kelime kelime senkron vurgu (kapalıysa cümle baştan tam görünür)
};

export const defaultSettings: Settings = { autoNext: false, loop: false, captions: true, sync: true };

export function loadSettings(): Settings {
  try {
    const raw = window.localStorage.getItem(SETTINGS_KEY);
    if (raw) {
      const value = JSON.parse(raw) as Partial<Settings>;
      return {
        autoNext: value.autoNext === true,
        loop: value.loop === true,
        captions: value.captions !== false,
        sync: value.sync !== false,
      };
    }
  } catch { /* tarayıcı depolaması kapalı olabilir */ }
  return defaultSettings;
}

export function saveSettings(settings: Settings) {
  try { window.localStorage.setItem(SETTINGS_KEY, JSON.stringify(settings)); } catch { /* sorun değil */ }
}
