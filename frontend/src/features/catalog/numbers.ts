/** The entered number, or null when the text is not one. The server decides whether it is allowed. */
export function readNumber(text: string): number | null {
  return /^-?\d+(\.\d+)?$/.test(text.trim()) ? Number(text) : null
}

/** As readNumber, but only for whole numbers of a size that the API can read. */
export function readWholeNumber(text: string): number | null {
  return /^-?\d{1,9}$/.test(text.trim()) ? Number(text) : null
}

/** A price with its two decimal places. */
export function formatPrice(price: number): string {
  return price.toFixed(2)
}
