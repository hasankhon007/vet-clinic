export type ButtonVariant = 'primary' | 'secondary' | 'danger'

const base =
  'inline-flex min-h-10 items-center justify-center gap-2 rounded-control border px-4 py-1.5 text-center font-medium disabled:cursor-default disabled:opacity-50'

const variants: Record<ButtonVariant, string> = {
  primary: 'border-accent bg-accent text-white enabled:hover:bg-accent-strong [a&]:hover:bg-accent-strong',
  secondary: 'border-control bg-surface text-ink enabled:hover:bg-canvas [a&]:hover:bg-canvas',
  danger: 'border-danger bg-surface text-danger enabled:hover:bg-danger-soft',
}

/** For a button, or a link that looks like one. */
export function buttonClass(variant: ButtonVariant): string {
  return `${base} ${variants[variant]}`
}

export const panelClass = 'rounded-panel border border-line bg-surface'

export const linkClass = 'font-medium text-accent underline underline-offset-2 hover:text-accent-strong'

export const dangerLinkClass = 'font-medium text-danger underline underline-offset-2 hover:text-danger-strong'

export const controlClass =
  'min-h-10 w-full min-w-0 rounded-control border border-control bg-surface px-3 py-1.5 aria-invalid:border-danger'
