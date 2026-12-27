import type { InjectionKey, Ref } from 'vue'
import type { GuideFrame } from '../../utils/guides'

/** The article's demo, for the numbered steps beside it. */
export const WALKTHROUGH: InjectionKey<{ frames: GuideFrame[]; current: Ref<number>; open: (index: number) => void }> = Symbol('walkthrough')
