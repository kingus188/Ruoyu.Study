const relationLabels: Record<string, string> = {
  derived_noun: '名词形式',
  derived_verb: '动词形式',
  derived_adjective: '形容词形式',
  derived_adverb: '副词形式',
  past_tense: '过去式',
  past_participle: '过去分词',
  ing_form: '-ing 形式',
  third_person_singular: '第三人称单数',
  plural: '复数',
  comparative: '比较级',
  superlative: '最高级',
}

const englishRelationLabels: Record<string, string> = {
  derived_noun: 'noun form',
  derived_verb: 'verb form',
  derived_adjective: 'adjective form',
  derived_adverb: 'adverb form',
  past_tense: 'past tense',
  past_participle: 'past participle',
  ing_form: '-ing form',
  third_person_singular: 'third-person singular',
  plural: 'plural',
  comparative: 'comparative',
  superlative: 'superlative',
}

export function familyRelationLabel(type: string, direction = 'outgoing') {
  return direction === 'incoming' ? '原词' : relationLabels[type] ?? '同族词'
}

/** English name of an outgoing relationship, used where the study view keeps learners in English. */
export function familyRelationEnglish(type: string) {
  return englishRelationLabels[type] ?? 'related word'
}
