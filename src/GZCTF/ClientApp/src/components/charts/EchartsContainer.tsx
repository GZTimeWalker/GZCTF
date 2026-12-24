import { useMantineColorScheme } from '@mantine/core'
import type { EChartsOption } from 'echarts'
import { LineChart, PieChart, RadarChart } from 'echarts/charts'
import {
  AxisPointerComponent,
  DataZoomComponent,
  GridComponent,
  LegendComponent,
  MarkLineComponent,
  MarkPointComponent,
  RadarComponent,
  ToolboxComponent,
  TooltipComponent,
} from 'echarts/components'
import * as echarts from 'echarts/core'
import type { EChartsInitOpts, EChartsType } from 'echarts/core'
import { CanvasRenderer, SVGRenderer } from 'echarts/renderers'
import { FC, useEffect, useRef } from 'react'

echarts.use([
  LineChart,
  PieChart,
  RadarChart,
  AxisPointerComponent,
  DataZoomComponent,
  GridComponent,
  LegendComponent,
  MarkLineComponent,
  MarkPointComponent,
  RadarComponent,
  ToolboxComponent,
  TooltipComponent,
  CanvasRenderer,
  SVGRenderer,
])

export interface EchartsContainerProps extends React.ComponentPropsWithoutRef<'div'> {
  option: EChartsOption
  opts?: EChartsInitOpts
  style?: React.CSSProperties
}

export const EchartsContainer: FC<EchartsContainerProps> = (props) => {
  const chartRef = useRef<HTMLDivElement>(null)
  const chartInstance = useRef<EChartsType | null>(null)
  const { option, opts, style, ...rest } = props

  const { colorScheme } = useMantineColorScheme()

  useEffect(() => {
    const container = chartRef.current
    if (!container) return

    const chart = echarts.init(container, colorScheme === 'dark' ? 'dark' : 'default', opts)
    chartInstance.current = chart

    const handleResize = () => chart.resize()
    window.addEventListener('resize', handleResize)

    return () => {
      window.removeEventListener('resize', handleResize)
      chart.dispose()
      chartInstance.current = null
    }
  }, [colorScheme])

  useEffect(() => {
    chartInstance.current?.setOption(option, true)
  }, [option, colorScheme])

  return <div ref={chartRef} style={style} {...rest} />
}
