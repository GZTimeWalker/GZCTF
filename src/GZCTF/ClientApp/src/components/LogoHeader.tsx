import { Group, GroupProps, Title } from '@mantine/core'
import { forwardRef } from 'react'
import { LogoBox } from '@Components/LogoBox'
import { useConfig } from '@Hooks/useConfig'
import classes from '@Styles/LogoHeader.module.css'

interface LogoHeaderProps extends GroupProps {
  logoSize?: string
}

export const LogoHeader = forwardRef<HTMLDivElement, LogoHeaderProps>(({ logoSize = '50px', ...props }, ref) => {
  const { config } = useConfig()
  return (
    <Group ref={ref} wrap="nowrap" align="center" justify="flex-start" gap="sm" {...props}>
      <LogoBox size={logoSize} pr="sm" />
      <Title textWrap="nowrap" className={classes.title}>
        {config?.title ?? 'GZ'}
        <span className={classes.brand}>::</span>CTF
      </Title>
    </Group>
  )
})
