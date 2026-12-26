import type { ButtonHTMLAttributes } from 'react'

export function Button({ type = 'button', ...props }: Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'className'>) {
  return (
    <button
      {...props}
      type={type}
      className="rounded bg-teal-700 px-4 py-2 font-medium text-white hover:bg-teal-800 disabled:opacity-50"
    />
  )
}
