#include <FGFDMExec.h>
#include <initialization/FGInitialCondition.h>
#include <input_output/FGGroundCallback.h>
#include <models/FGAerodynamics.h>
#include <models/FGAuxiliary.h>
#include <models/FGFCS.h>
#include <models/FGGroundReactions.h>
#include <models/FGInertial.h>
#include <models/FGPropagate.h>
#include <models/FGPropulsion.h>
#include <models/propulsion/FGTurbine.h>

#include <algorithm>
#include <cmath>
#include <memory>
#include <stdexcept>
#include <string>

namespace {
    constexpr double FeetToMeters = 0.3048;
    constexpr double SimulationStep = 0.01;
    thread_local std::string lastError;

    // This ABI only crosses the native boundary with primitives and opaque handles.
    struct GroundSample {
        double height, normalX, normalY, normalZ;
    };
    using SampleGround = int (__cdecl *)(double east, double north, GroundSample* out);

    struct State {
        double east, up, north;
        double velocityEast, velocityUp, velocityNorth;
        double roll, pitch, heading, calibratedKnots, alpha, airbrakePosition;
        int grounded, stallWarning, afterburning;
    };

    JSBSim::FGLocation MakeOrigin(const JSBSim::FGInertial& inertial)
    {
        JSBSim::FGLocation origin;
        origin.SetEllipse(inertial.GetSemimajor(), inertial.GetSemiminor());
        origin.SetPositionGeodetic(0.0, 0.0, 0.0);
        return origin;
    }

    class SceneGround final : public JSBSim::FGGroundCallback {
    public:
        SceneGround(JSBSim::FGLocation origin, SampleGround sample)
            : origin(origin), sample(sample) {}

        double GetAGLevel(double, const JSBSim::FGLocation& location,
                         JSBSim::FGLocation& contact, JSBSim::FGColumnVector3& normal,
                         JSBSim::FGColumnVector3& velocity, JSBSim::FGColumnVector3& angular) const override
        {
            const auto local = origin.LocationToLocal(location);
            GroundSample ground{0.0, 0.0, 1.0, 0.0};
            if (sample && !sample(local(2) * FeetToMeters, local(1) * FeetToMeters, &ground))
                ground = {0.0, 0.0, 1.0, 0.0};

            const double down = -ground.height / FeetToMeters;
            contact = origin.LocalToLocation({local(1), local(2), down});
            normal = origin.GetTl2ec() * JSBSim::FGColumnVector3(ground.normalZ, ground.normalX, -ground.normalY);
            velocity = {};
            angular = {};
            return down - local(3);
        }

    private:
        JSBSim::FGLocation origin;
        SampleGround sample;
    };

    struct Aircraft {
        SGPath root;
        std::string model;
        SampleGround sample;
        std::unique_ptr<JSBSim::FGFDMExec> sim;
        JSBSim::FGLocation origin;

        Aircraft(const char* path, const char* name, SampleGround callback)
            : root(SGPath::fromUtf8(path)), model(name), sample(callback) {}

        void Reset(double height, double heading, double speed, double pitch, double throttle)
        {
            auto next = std::make_unique<JSBSim::FGFDMExec>();
            next->SetDebugLevel(0);
            next->SetRootDir(root);
            next->SetAircraftPath(SGPath("aircraft"));
            next->SetEnginePath(SGPath("engine"));
            next->SetSystemsPath(SGPath("systems"));
            if (!next->LoadModel(model))
                throw std::runtime_error("JSBSim could not load " + model);

            origin = MakeOrigin(*next->GetInertial());
            next->GetInertial()->SetGroundCallback(new SceneGround(origin, sample));
            next->Setdt(SimulationStep);
            auto ic = next->GetIC();
            ic->SetLongitudeDegIC(0.0);
            ic->SetGeodLatitudeDegIC(0.0);
            ic->SetAltitudeASLFtIC(height / FeetToMeters);
            ic->SetPsiDegIC(heading);
            ic->SetThetaDegIC(pitch);
            ic->SetVNorthFpsIC(speed / FeetToMeters);
            next->GetFCS()->SetGearCmd(1.0);
            next->GetFCS()->SetGearPos(1.0);
            if (!next->RunIC())
                throw std::runtime_error("JSBSim could not initialize " + model);
            next->GetPropulsion()->InitRunning(-1);
            sim = std::move(next);
            Commands(0.0, 0.0, 0.0, throttle, false, true, false);
        }

        void Commands(double pitch, double roll, double yaw, double throttle, bool brake, bool gear, bool airbrake)
        {
            auto fcs = sim->GetFCS();
            fcs->SetDeCmd(-std::clamp(pitch, -1.0, 1.0));
            fcs->SetDaCmd(std::clamp(roll, -1.0, 1.0));
            fcs->SetDrCmd(-std::clamp(yaw, -1.0, 1.0));
            fcs->SetDsCmd(std::clamp(yaw, -1.0, 1.0));
            fcs->SetThrottleCmd(-1, std::clamp(throttle, 0.0, 2.0));
            fcs->SetDsbCmd(airbrake ? 1.0 : 0.0);
            fcs->SetMixtureCmd(-1, 1.0);
            fcs->SetGearCmd(gear ? 1.0 : 0.0);
            fcs->SetLBrake(brake ? 1.0 : 0.0);
            fcs->SetRBrake(brake ? 1.0 : 0.0);
            fcs->SetCBrake(brake ? 1.0 : 0.0);
        }

        State Read() const
        {
            const auto propagate = sim->GetPropagate();
            const auto local = origin.LocationToLocal(propagate->GetLocation());
            const auto vel = origin.GetTec2l() * propagate->GetLocation().GetTl2ec() * propagate->GetVel();
            const auto angles = propagate->GetEuler();
            const auto aux = sim->GetAuxiliary();
            bool afterburning = false;
            const auto propulsion = sim->GetPropulsion();
            for (size_t i = 0; i < propulsion->GetNumEngines(); ++i)
            {
                const auto engine = propulsion->GetEngine(static_cast<unsigned int>(i));
                if (engine->GetType() == JSBSim::FGEngine::etTurbine &&
                    static_cast<const JSBSim::FGTurbine*>(engine.get())->GetAugmentation())
                    afterburning = true;
            }
            State state{
                local(2) * FeetToMeters, -local(3) * FeetToMeters, local(1) * FeetToMeters,
                vel(2) * FeetToMeters, -vel(3) * FeetToMeters, vel(1) * FeetToMeters,
                angles(1), angles(2), angles(3), aux->GetVcalibratedKTS(), aux->Getalpha(),
                sim->GetFCS()->GetDsbPos(JSBSim::ofNorm),
                sim->GetGroundReactions()->GetWOW() ? 1 : 0, sim->GetAerodynamics()->GetStallWarn() > 0.5 ? 1 : 0,
                afterburning ? 1 : 0
            };
            if (!std::isfinite(state.east) || !std::isfinite(state.up) || !std::isfinite(state.north) ||
                !std::isfinite(state.velocityEast) || !std::isfinite(state.velocityUp) || !std::isfinite(state.velocityNorth) ||
                !std::isfinite(state.roll) || !std::isfinite(state.pitch) || !std::isfinite(state.heading) ||
                !std::isfinite(state.calibratedKnots) || !std::isfinite(state.alpha))
                throw std::runtime_error("JSBSim produced a non-finite flight state.");
            return state;
        }
    };

    template<typename Work> int Try(Work work) noexcept
    {
        try {
            work();
            return 1;
        } catch (const std::exception& error) {
            lastError = error.what();
        } catch (...) {
            lastError = "Unexpected JSBSim native error.";
        }
        return 0;
    }
}

extern "C" {
    __declspec(dllexport) const char* fl_version() noexcept { return JSBSIM_VERSION; }
    __declspec(dllexport) int fl_abi_version() noexcept { return 2; }
    __declspec(dllexport) const char* fl_error() noexcept { return lastError.c_str(); }

    __declspec(dllexport) int fl_create(const char* path, const char* model, SampleGround ground, Aircraft** out) noexcept
    {
        return Try([&] { *out = new Aircraft(path, model, ground); });
    }

    __declspec(dllexport) void fl_destroy(Aircraft* plane) noexcept { delete plane; }

    __declspec(dllexport) int fl_reset(Aircraft* plane, double height, double heading, double speed,
                                      double pitch, double throttle, State* out) noexcept
    {
        return Try([&] {
            plane->Reset(height, heading, speed, pitch, throttle);
            *out = plane->Read();
        });
    }

    __declspec(dllexport) int fl_step(Aircraft* plane, int ticks, double pitch, double roll, double yaw,
                                     double throttle, int brake, int gear, int airbrake, State* out) noexcept
    {
        return Try([&] {
            plane->Commands(pitch, roll, yaw, throttle, brake != 0, gear != 0, airbrake != 0);
            for (int i = 0; i < ticks; i++)
                if (!plane->sim->Run())
                    throw std::runtime_error("JSBSim stopped before completing the step.");
            *out = plane->Read();
        });
    }
}
