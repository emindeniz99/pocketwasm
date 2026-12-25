// A mistake that only JZ finds: rules.mjs has no rule for it. The message has to name line 4.
/** @param {string} s */
export function f(s) {
  return Object.getPrototypeOf(s)
}
