// Resolves once nothing is moving the element, so a measured box is its resting box.
// Vue starts an enter transition two frames after inserting an element, and reduced motion still
// paints the first frame. Endless animations such as spinners are ignored.
module.exports = locator => locator.evaluate(async element => {
  const frame = () => new Promise(resolve => requestAnimationFrame(resolve))
  await frame()
  await frame()
  for (;;) {
    const moving = document.getAnimations().filter(animation => animation.effect.target?.contains(element)
      && animation.playState === 'running' && Number.isFinite(animation.effect.getComputedTiming().endTime))
    if (!moving.length) return
    // A cancelled animation rejects; it has stopped moving the element too.
    await Promise.allSettled(moving.map(animation => animation.finished))
    await frame()
  }
})
