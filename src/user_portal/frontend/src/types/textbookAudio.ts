export interface TextbookDocument {
  id: string
  title: string
  subject: string | null
  grade: string | null
  audioCount: number
}

/** Structure node; the server already pruned branches without audio. `audioCount` counts direct audio only. */
export interface TextbookStructureNode {
  id: string
  levelName: string
  name: string
  path: string
  audioCount: number
  children: TextbookStructureNode[]
}

export interface TextbookNodeAudio {
  id: string
  fileName: string
  contentType: string
  sizeBytes: number
}

/** A node audio row bound to the node it was listed under; a selected Unit plays its Sections too. */
export interface TextbookTrack extends TextbookNodeAudio {
  nodeId: string
  nodeName: string
  nodePath: string
}

export interface TextbookPlayback {
  audioId: string
  url: string
  expiresAt: string
}
