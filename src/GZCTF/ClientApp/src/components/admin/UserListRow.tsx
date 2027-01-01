import { Avatar, Badge, Text, Tooltip } from '@mantine/core'
import { mdiEyeOffOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { HighlightedText } from '@Components/admin/HighlightedText'
import { RoleColorMap } from '@Components/admin/userRole'
import { MetadataFieldsSummary } from '@Components/metadata/MetadataFieldsSummary'
import { Role, UserInfoModel, UserMetadataField, UserMetadataFieldSource, UserSearchMatchModel } from '@Api'
import classes from '@Styles/Users.module.css'

interface UserListRowProps {
  user: UserInfoModel
  selected: boolean
  matches?: UserSearchMatchModel[]
  searchQuery?: string
  /** All metadata fields, including hidden ones, used for match labels */
  metadataFields: UserMetadataField[]
  /** Non-hidden metadata fields shown as the row summary outside search mode */
  displayFields: UserMetadataField[]
  onSelect: (id: string) => void
}

export const UserListRow: FC<UserListRowProps> = ({
  user,
  selected,
  matches,
  searchQuery,
  metadataFields,
  displayFields,
  onSelect,
}) => {
  const { t } = useTranslation()
  const isSearching = Boolean(searchQuery)
  const isInactive = user.emailConfirmed === false
  const role = user.role ?? Role.User
  const emailField = metadataFields.find((field) => field.source === UserMetadataFieldSource.Email)
  const showEmail = emailField?.hidden !== true
  const summaryFields = displayFields.filter((field) => field.source !== UserMetadataFieldSource.Email)

  const getBaseFieldLabel = (field: string): string => {
    switch (field.toLowerCase()) {
      case 'id':
        return t('admin.label.users.id')
      case 'username':
        return t('account.label.username')
      case 'email':
        return t('account.label.email')
      case 'phone':
        return t('account.label.phone')
      default:
        return field
    }
  }

  const renderMatchLabel = (match: UserSearchMatchModel): ReactNode => {
    if (!match.isMetadata) {
      const label = getBaseFieldLabel(match.field)
      return (
        <span className={classes.matchField} title={label}>
          <span className={classes.matchFieldText}>{label}</span>
        </span>
      )
    }

    const field = metadataFields.find((item) => item.key === match.field)
    const label = field?.displayName || match.field

    return (
      <span className={classes.matchField} title={label}>
        <span className={classes.matchFieldText}>{label}</span>
        {field?.hidden && (
          <Tooltip label={t('metadata.tooltip.hidden')} withArrow>
            <span role="img" aria-label={t('metadata.tooltip.hidden')} className={classes.matchHiddenIcon}>
              <Icon path={mdiEyeOffOutline} size={0.55} />
            </span>
          </Tooltip>
        )}
      </span>
    )
  }

  return (
    <div className={classes.userRow} data-active={selected || undefined} data-user-id={user.id ?? undefined}>
      <div
        role="button"
        tabIndex={0}
        className={classes.userRowButton}
        aria-current={selected ? 'true' : undefined}
        onClick={() => {
          if (user.id) onSelect(user.id)
        }}
        onKeyDown={(event) => {
          if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault()
            if (user.id) onSelect(user.id)
          }
        }}
      >
        <Avatar size={36} radius="xl" src={user.avatar} alt="" className={classes.userRowAvatar}>
          {user.userName?.slice(0, 1) ?? 'U'}
        </Avatar>
        <div className={classes.userRowIdentity}>
          <div className={classes.userRowHeader}>
            <Text
              size="sm"
              fw={700}
              ff="monospace"
              truncate
              className={classes.userRowName}
              title={user.userName ?? undefined}
            >
              <HighlightedText text={user.userName ?? ''} query={searchQuery} />
            </Text>
            <div className={classes.userRowBadges}>
              {isInactive && (
                <Badge size="xs" variant="light" color="orange" className={classes.roleBadge}>
                  {t('admin.label.users.inactive')}
                </Badge>
              )}
              <Badge size="xs" variant="light" color={RoleColorMap.get(role)} className={classes.roleBadge}>
                {role}
              </Badge>
            </div>
          </div>
          {showEmail && (
            <Text size="xs" c="dimmed" truncate className={classes.userRowEmail} title={user.email ?? undefined}>
              <HighlightedText text={user.email ?? t('admin.placeholder.empty')} query={searchQuery} />
            </Text>
          )}
          {isSearching
            ? matches &&
              matches.length > 0 && (
                <div className={classes.matchList}>
                  {matches.map((match, index) => (
                    <div key={`${match.field}-${index}`} className={classes.matchItem}>
                      {renderMatchLabel(match)}
                      <Text
                        size="xs"
                        lineClamp={2}
                        className={classes.matchValue}
                        title={match.value}
                        data-match-field={match.field}
                        data-match-metadata={match.isMetadata ? 'true' : undefined}
                      >
                        <HighlightedText text={match.value} query={searchQuery} />
                      </Text>
                    </div>
                  ))}
                </div>
              )
            : summaryFields.length > 0 && (
                <MetadataFieldsSummary
                  fields={summaryFields}
                  metadata={user.metadata}
                  phone={user.phone}
                  email={user.email}
                  size="xs"
                  lineClamp={1}
                  maxItems={1}
                  hideWhenEmpty
                  className={classes.metaSummary}
                />
              )}
        </div>
      </div>
    </div>
  )
}
