import { Box, BoxProps, Text, type MantineSize, type TextProps } from '@mantine/core'
import cx from 'clsx'
import { FC, useRef, useState, useCallback, type MouseEventHandler } from 'react'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import classes from '@Styles/ScrollingText.module.css'

interface ScrollingTextProps extends BoxProps {
  text: string
  onClick?: () => void
  onMouseEnter?: MouseEventHandler<HTMLDivElement>
  size?: MantineSize
  speedCharPerSec?: number
  textProps?: TextProps
}

export const ScrollingText: FC<ScrollingTextProps> = ({
  text,
  onClick,
  size,
  speedCharPerSec = 3.2,
  className,
  textProps,
  onMouseEnter,
  ...boxProps
}) => {
  const containerRef = useRef<HTMLDivElement>(null)
  const textRef = useRef<HTMLDivElement>(null)
  const [overflow, setOverflow] = useState(false)
  const [duration, setDuration] = useState(4)
  const { className: textClassName, ...restTextProps } = textProps ?? {}

  useSyncOnChange([text], () => {
    setOverflow(false)
  })

  const handleMeasure = useCallback(() => {
    const c = containerRef.current
    const t = textRef.current
    if (!c || !t) return

    const fontSize = parseFloat(getComputedStyle(t).fontSize || '14') || 14
    const textWidth = t.scrollWidth
    const extra = textWidth - c.clientWidth
    const isOverflow = extra > 0

    if (isOverflow) {
      const duration = textWidth / (speedCharPerSec * fontSize)
      setDuration(Math.max(3, duration))
      setOverflow(true)
    } else {
      setOverflow(false)
    }
  }, [speedCharPerSec])

  return (
    <Box
      ref={containerRef}
      className={cx(classes.container, className)}
      onClick={onClick}
      onMouseEnter={(event) => {
        handleMeasure()
        onMouseEnter?.(event)
      }}
      data-scroll={overflow || undefined}
      __vars={{ '--scroll-time': `${duration}s` }}
      {...boxProps}
    >
      <div className={classes.textWrapper}>
        <Text ref={textRef} className={cx(classes.text, textClassName)} {...restTextProps} title={text} fz={size}>
          {text}
        </Text>
        {overflow && (
          <Text className={cx(classes.text, classes.clone, textClassName)} {...restTextProps} fz={size} aria-hidden>
            {text}
          </Text>
        )}
      </div>
    </Box>
  )
}
