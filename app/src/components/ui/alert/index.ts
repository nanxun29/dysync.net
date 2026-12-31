import type { VariantProps } from "class-variance-authority"
import { cva } from "class-variance-authority"

export { default as Alert } from "./Alert.vue"
export { default as AlertDescription } from "./AlertDescription.vue"
export { default as AlertTitle } from "./AlertTitle.vue"

export const alertVariants = cva(
  "relative w-full rounded-lg border bg-card px-3.5 py-2.5 text-sm grid has-[>svg]:grid-cols-[calc(var(--spacing)*4)_1fr] grid-cols-[0_1fr] has-[>svg]:gap-x-2.5 gap-y-0.5 items-start [&>svg]:size-4 [&>svg]:translate-y-0.5",
  {
    variants: {
      variant: {
        default: "text-card-foreground [&>svg]:text-muted-foreground",
        destructive:
          "border-l-[3px] border-l-destructive text-foreground [&>svg]:text-destructive *:data-[slot=alert-title]:text-destructive",
        warning:
          "border-l-[3px] border-l-amber-500 text-foreground [&>svg]:text-amber-600 dark:[&>svg]:text-amber-400",
        success:
          "border-l-[3px] border-l-emerald-500 text-foreground [&>svg]:text-emerald-600 dark:[&>svg]:text-emerald-400",
        info:
          "border-l-[3px] border-l-sky-500 text-foreground [&>svg]:text-sky-600 dark:[&>svg]:text-sky-400",
      },
    },
    defaultVariants: {
      variant: "default",
    },
  },
)

export type AlertVariants = VariantProps<typeof alertVariants>
