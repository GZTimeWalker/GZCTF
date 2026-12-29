import { Stack } from '@mantine/core'
import { FC } from 'react'
import { ScoreboardProps, ScoreboardTable } from '@Components/ScoreboardTable'
import { TeamRank } from '@Components/TeamRank'
import { MobileScoreboardTable } from '@Components/mobile/ScoreboardTable'

interface MobileScoreboardProps extends ScoreboardProps {
  isVertical: boolean
  showTeamRank: boolean
}

const MobileScoreboard: FC<MobileScoreboardProps> = ({ isVertical, showTeamRank, divisionId, setDivisionId }) => (
  <Stack pt="md">
    {showTeamRank && <TeamRank />}
    {isVertical ? (
      <MobileScoreboardTable divisionId={divisionId} setDivisionId={setDivisionId} />
    ) : (
      <ScoreboardTable divisionId={divisionId} setDivisionId={setDivisionId} />
    )}
  </Stack>
)

export default MobileScoreboard
