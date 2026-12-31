import { Button as BaseButton } from '@base-ui/react/button'
import type { ComponentProps } from 'react'

type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'icon'

const variants: Record<ButtonVariant, string> = {
  primary: 'border-transparent bg-accent text-accent-ink hover:bg-accent-strong',
  secondary: 'border-border bg-surface-raised text-foreground hover:bg-surface-soft',
  ghost: 'border-transparent bg-transparent text-muted hover:bg-surface-soft hover:text-foreground',
  icon: 'size-11 border-border bg-surface-raised p-0 text-foreground hover:bg-surface-soft',
}

type ButtonProps = Omit<ComponentProps<typeof BaseButton>, 'className'> & {
  className?: string
  variant?: ButtonVariant
}

export function Button({ className, variant = 'secondary', ...props }: ButtonProps) {
  return (
    <BaseButton
      {...props}
      className={[
        'inline-flex min-h-11 items-center justify-center gap-2 rounded-xl border px-4 py-2 text-sm font-medium transition-colors disabled:pointer-events-none disabled:opacity-60',
        variants[variant],
        className,
      ].filter(Boolean).join(' ')}
    />
  )
}
