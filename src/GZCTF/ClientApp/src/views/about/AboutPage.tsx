import { FC, lazy, Suspense } from 'react'
import { useTranslation } from 'react-i18next'
import { PageLoading } from '@Components/PageLoading'
import { WithNavBar } from '@Components/WithNavbar'
import { useIsMobile } from '@Utils/ThemeOverride'
import { ValidatedRepoMeta } from '@Hooks/useConfig'
import { usePageTitle } from '@Hooks/usePageTitle'
import { AboutMeta } from './types'

const DesktopAbout = lazy(() => import('./DesktopAbout'))
const MobileAbout = lazy(() => import('./MobileAbout'))

const AboutPage: FC = () => {
  const { repo, valid, rawTag: tag, sha, buildTime } = ValidatedRepoMeta()
  const { t } = useTranslation()
  const isMobile = useIsMobile()

  usePageTitle(t('common.title.about'))

  const meta: AboutMeta = { repo, valid, tag, sha, buildTime }

  return (
    <WithNavBar minWidth={0}>
      <Suspense fallback={<PageLoading />}>
        {isMobile ? <MobileAbout {...meta} /> : <DesktopAbout {...meta} />}
      </Suspense>
    </WithNavBar>
  )
}

export default AboutPage
