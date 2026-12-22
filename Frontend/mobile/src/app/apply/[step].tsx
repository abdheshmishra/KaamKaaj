import { Redirect, useLocalSearchParams } from 'expo-router'
import { stepsFor, type Application, type StepName, type Versioned } from '../../api/applications'
import { CompanyDocumentsStep, CompanyStep } from '../../apply/CompanySteps'
import { DocumentsStep, PersonalStep } from '../../apply/PersonSteps'
import { WithApplication } from '../../apply/WithApplication'
import { AreasStep, HoursStep, RatesStep, ServicesStep } from '../../apply/WorkSteps'

/** P-02…P-07, CO-01, CO-02: one step of the sign-up. A step the application doesn't have goes to the review. */
export default function ApplicationStep() {
  const { step } = useLocalSearchParams<{ step: StepName }>()
  return (
    <WithApplication render={(versioned) => {
      if (!step || !stepsFor(versioned.data.type).includes(step)) return <Redirect href="/apply/review" />
      return <StepSwitch key={`${versioned.data.applicationId}-${step}`} versioned={versioned} step={step} />
    }} />
  )
}

function StepSwitch({ versioned, step }: { versioned: Versioned<Application>; step: StepName }) {
  switch (step) {
    case 'personal': return <PersonalStep versioned={versioned} />
    case 'documents': return <DocumentsStep versioned={versioned} />
    case 'services': return <ServicesStep versioned={versioned} />
    case 'rates': return <RatesStep versioned={versioned} />
    case 'areas': return <AreasStep versioned={versioned} />
    case 'availability': return <HoursStep versioned={versioned} />
    case 'company': return <CompanyStep versioned={versioned} />
    case 'company-documents': return <CompanyDocumentsStep versioned={versioned} />
  }
}
