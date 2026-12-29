import { Stack } from '@mantine/core'
import { FC } from 'react'
import { ScoreboardProps, ScoreboardTable } from '@Components/ScoreboardTable'
import { WithGameTab } from '@Components/WithGameTab'
import { ScoreTimeLine } from '@Components/charts/ScoreTimeLine'

const DesktopScoreboard: FC<ScoreboardProps> = ({ divisionId, setDivisionId }) => (
  <WithGameTab>
    <Stack pb="2rem">
      <ScoreTimeLine divisionId={divisionId} />
      <ScoreboardTable divisionId={divisionId} setDivisionId={setDivisionId} />
    </Stack>
  </WithGameTab>
)

export default DesktopScoreboard
