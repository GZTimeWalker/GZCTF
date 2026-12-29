import { Text } from '@mantine/core'
import { FC } from 'react'

interface SelectOptionTextProps {
  label: string
}

export const SelectOptionText: FC<SelectOptionTextProps> = ({ label }) => (
  <Text size="sm" truncate title={label}>
    {label}
  </Text>
)
