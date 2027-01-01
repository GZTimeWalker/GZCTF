import { Button } from '@mantine/core'
import { mdiPlus } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { RequireRole } from '@Components/WithRole'
import { useUserRole } from '@Hooks/useUser'
import { Role } from '@Api'
import misc from '@Styles/Misc.module.css'

export const PostsCreateButton: FC = () => {
  const { role } = useUserRole()
  const { t } = useTranslation()

  if (!RequireRole(Role.Admin, role)) return null

  return (
    <Button
      component={Link}
      className={misc.fixedButton}
      __vars={{
        '--fixed-right': 'calc(0.1 * (100vw - 70px - 2rem) + 1rem)',
        '--fixed-bottom': '6rem',
      }}
      variant="filled"
      size="md"
      leftSection={<Icon path={mdiPlus} size={1} />}
      to="/posts/new/edit"
    >
      {t('post.button.new')}
    </Button>
  )
}
