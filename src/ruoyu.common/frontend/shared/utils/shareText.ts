/**
 * Where a piece of text is about to be sent from, decided from the browser itself.
 *
 * - `wechat`: WeChat or WeCom's in-app browser. It blocks jumps to other apps and has no share
 *   sheet, so text can only be copied.
 * - `mobile`: a phone or tablet browser (iOS/iPadOS or Android) that can open WeChat or Messages.
 * - `desktop`: anything else; text is copied and pasted by hand.
 */
export type ShareEnvironment = 'wechat' | 'mobile' | 'desktop'
export type SharePlatform = 'ios' | 'android' | 'other'

export interface ShareContext {
  environment: ShareEnvironment
  platform: SharePlatform
  /** The system share sheet (`navigator.share`) is offered only on mobile browsers that have it. */
  canShare: boolean
}

export interface ShareProbe {
  userAgent: string
  maxTouchPoints: number
  hasShare: boolean
}

export const WECHAT_URL = 'weixin://'

export function detectShareContext({ userAgent, maxTouchPoints, hasShare }: ShareProbe): ShareContext {
  // iPadOS reports a desktop Mac user agent; touch points tell them apart.
  const platform: SharePlatform = /iPhone|iPad|iPod/i.test(userAgent) || (/Macintosh/i.test(userAgent) && maxTouchPoints > 1)
    ? 'ios'
    : /Android/i.test(userAgent) ? 'android' : 'other'
  // WeCom (wxwork) also reports MicroMessenger.
  const environment: ShareEnvironment = /MicroMessenger/i.test(userAgent) ? 'wechat' : platform === 'other' ? 'desktop' : 'mobile'
  return { environment, platform, canShare: environment === 'mobile' && hasShare }
}

/** A Messages/SMS link with the body filled in and no recipient; iOS and Android separate the body differently. */
export function smsHref(platform: SharePlatform, body: string): string {
  return `sms:${platform === 'ios' ? '&' : '?'}body=${encodeURIComponent(body)}`
}
