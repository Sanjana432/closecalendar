# Engineering walkthrough

## Reproduce the comparison

Use the [README setup](README.md) to start the bundled demo and run the checks.

Run the original, amendment, and cancellation cases. Compare the already closed periods with the changed period and the remaining recognized amount.

## Verify the result

The close total reconciles in integer cents. A correction changes the intended periods while preserving the earlier locked results.

## Explain the tradeoff

The project implements an explicit example allocation policy. A real close also needs documented approvals, policy-specific treatment, and multi-currency support.
