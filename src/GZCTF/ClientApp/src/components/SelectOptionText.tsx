import { Text } from '@mantine/core'
import { FC } from 'react'
import misc from '@Styles/Misc.module.css'

interface SelectOptionTextProps {
  label: string
}

export const SelectOptionText: FC<SelectOptionTextProps> = ({ label }) => (
  <Text size="sm" lineClamp={1} className={misc.wordBreakAll} title={label}>
    {label}
  </Text>
)
