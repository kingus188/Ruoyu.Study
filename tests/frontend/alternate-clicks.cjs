// The study layer drops a second tap on the same spot just after the screen changed (useRepeatedTapGuard).
// Scripted clicks are faster than any learner, so consecutive clicks land on opposite ends of wide buttons.
module.exports = page => {
  const locator = Object.getPrototypeOf(page.locator('body'))
  if (locator.alternates) return
  locator.alternates = true
  const { click, check } = locator
  const lasts = new WeakMap()
  // A radio button is too small for two ends.
  locator.check = async function (options) { await this.page().waitForTimeout(500); return check.call(this, options) }
  locator.click = async function (options = {}) {
    if (options.position) return click.call(this, options)
    await this.waitFor(options.timeout ? { timeout: options.timeout } : {})
    const box = await this.boundingBox(), page = this.page(), last = lasts.get(page) ?? -Infinity
    if (!box || box.width <= 120) { if (box) lasts.set(page, box.x + box.width / 2); return click.call(this, options) }
    const sides = [box.width * .15, box.width * .85]
    const x = Math.abs(box.x + sides[0] - last) > Math.abs(box.x + sides[1] - last) ? sides[0] : sides[1]
    lasts.set(page, box.x + x)
    return click.call(this, { ...options, position: { x, y: box.height / 2 } })
  }
}
