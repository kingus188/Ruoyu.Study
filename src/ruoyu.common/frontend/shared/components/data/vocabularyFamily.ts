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

export function familyRelationLabel(type: string, direction = 'outgoing') {
  return direction === 'incoming' ? '原词' : relationLabels[type] ?? '同族词'
}
