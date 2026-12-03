/*
 * Minimal Google IMA SDK integration: VMAP pre-roll only. Off unless VITE_ENABLE_ADS=true.
 * The SDK has no bundled types, so its objects are typed as `any`.
 */

declare global {
  interface Window {
    google?: { ima?: any };
  }
}

const IMA_SDK_URL = 'https://imasdk.googleapis.com/js/sdkloader/ima3.js';
const AD_LOAD_TIMEOUT_MS = 12_000;

let sdkPromise: Promise<any> | null = null;

export function loadImaSdk(): Promise<any> {
  if (window.google?.ima) {
    return Promise.resolve(window.google.ima);
  }
  if (sdkPromise) {
    return sdkPromise;
  }

  sdkPromise = new Promise((resolve, reject) => {
    const script = document.createElement('script');
    script.src = IMA_SDK_URL;
    script.async = true;
    script.onload = () => (window.google?.ima ? resolve(window.google.ima) : reject(new Error('IMA SDK missing after load')));
    script.onerror = () => {
      sdkPromise = null;
      reject(new Error('IMA SDK failed to load (blocked by an ad blocker?)'));
    };
    document.head.appendChild(script);
  });
  return sdkPromise;
}

export interface PrerollOptions {
  adTagUrl: string;
  adContainer: HTMLElement;
  video: HTMLVideoElement;
}

/**
 * Plays the pre-roll from a VMAP/VAST tag. Resolves when content should start: after the ads,
 * or immediately on any ad error, timeout, or ad-blocker. Never rejects, so content always plays.
 */
export async function playPreroll({ adTagUrl, adContainer, video }: PrerollOptions): Promise<void> {
  let ima: any;
  try {
    ima = await loadImaSdk();
  } catch (error) {
    console.warn('[ads] skipping pre-roll:', error);
    return;
  }

  await new Promise<void>((resolve) => {
    let finished = false;
    let adsManager: any = null;
    const displayContainer = new ima.AdDisplayContainer(adContainer, video);
    const adsLoader = new ima.AdsLoader(displayContainer);

    const finish = (reason: string) => {
      if (finished) return;
      finished = true;
      window.clearTimeout(loadTimer);
      console.info(`[ads] pre-roll finished: ${reason}`);
      try {
        adsManager?.destroy();
        adsLoader.destroy();
        displayContainer.destroy();
      } catch {
        // Ignore SDK teardown errors.
      }
      resolve();
    };

    const loadTimer = window.setTimeout(() => finish('timeout'), AD_LOAD_TIMEOUT_MS);

    adsLoader.addEventListener(ima.AdErrorEvent.Type.AD_ERROR, (event: any) => finish(`loader error: ${event.getError?.()}`));
    adsLoader.addEventListener(ima.AdsManagerLoadedEvent.Type.ADS_MANAGER_LOADED, (event: any) => {
      window.clearTimeout(loadTimer);
      adsManager = event.getAdsManager(video);
      adsManager.addEventListener(ima.AdErrorEvent.Type.AD_ERROR, () => finish('ad error'));
      adsManager.addEventListener(ima.AdEvent.Type.CONTENT_PAUSE_REQUESTED, () => video.pause());
      adsManager.addEventListener(ima.AdEvent.Type.CONTENT_RESUME_REQUESTED, () => finish('content resume'));
      adsManager.addEventListener(ima.AdEvent.Type.ALL_ADS_COMPLETED, () => finish('all ads completed'));
      try {
        const width = adContainer.clientWidth || 640;
        const height = adContainer.clientHeight || 360;
        adsManager.init(width, height, ima.ViewMode.NORMAL);
        adsManager.start();
      } catch (error) {
        finish(`start failed: ${String(error)}`);
      }
    });

    // Must run inside the click that started playback (user activation).
    displayContainer.initialize();

    const request = new ima.AdsRequest();
    request.adTagUrl = adTagUrl;
    request.linearAdSlotWidth = adContainer.clientWidth || 640;
    request.linearAdSlotHeight = adContainer.clientHeight || 360;
    adsLoader.requestAds(request);
  });
}
