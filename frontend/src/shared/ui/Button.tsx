import type { ButtonHTMLAttributes } from 'react'
import { buttonClass, type ButtonVariant } from './styles'

interface ButtonProps extends Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'className'> {
  variant?: ButtonVariant
}

export function Button({ type = 'button', variant = 'primary', ...props }: ButtonProps) {
  return <button {...props} type={type} className={buttonClass(variant)} />
}
