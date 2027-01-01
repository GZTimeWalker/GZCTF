import { Text, TextProps } from '@mantine/core'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { useLanguage } from '@Utils/I18n'
import { formatMetadataValue } from '@Utils/Metadata'
import { UserMetadataField } from '@Api'

interface MetadataValueProps extends Omit<TextProps, 'children'> {
  field: UserMetadataField
  value: unknown
  placeholder?: string
  title?: string
}

export const MetadataValue: FC<MetadataValueProps> = ({
  field,
  value,
  placeholder = '—',
  size = 'sm',
  c,
  title,
  ...rest
}) => {
  const { t } = useTranslation()
  const { locale } = useLanguage()

  const text = formatMetadataValue(field, value, locale, {
    yes: t('metadata.value.yes'),
    no: t('metadata.value.no'),
  })

  if (!text) {
    return (
      <Text component="span" size={size} c="dimmed" {...rest}>
        {placeholder}
      </Text>
    )
  }

  return (
    <Text component="span" size={size} c={c} title={title ?? text} {...rest}>
      {text}
    </Text>
  )
}
