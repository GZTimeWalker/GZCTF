import { FC, Suspense, lazy, useState } from 'react'
import { useParams } from 'react-router'
import { PageLoading } from '@Components/PageLoading'
import { WithNavBar } from '@Components/WithNavbar'
import { useIsMobile } from '@Utils/ThemeOverride'
import { useGameTeamInfo } from '@Hooks/useGame'

const DesktopScoreboard = lazy(() => import('./DesktopScoreboard'))
const MobileScoreboard = lazy(() => import('./MobileScoreboard'))

const ScoreboardPage: FC = () => {
  const { id } = useParams()
  const numId = parseInt(id ?? '-1')
  const { teamInfo, error } = useGameTeamInfo(numId)

  const [divisionId, setDivisionId] = useState<number | null>(null)
  const isMobile = useIsMobile(1080)
  const isVertical = useIsMobile()

  return (
    <WithNavBar width="90%" minWidth={0}>
      <Suspense fallback={<PageLoading />}>
        {isMobile ? (
          <MobileScoreboard
            isVertical={isVertical}
            showTeamRank={!!teamInfo && !error}
            divisionId={divisionId}
            setDivisionId={setDivisionId}
          />
        ) : (
          <DesktopScoreboard divisionId={divisionId} setDivisionId={setDivisionId} />
        )}
      </Suspense>
    </WithNavBar>
  )
}

export default ScoreboardPage
